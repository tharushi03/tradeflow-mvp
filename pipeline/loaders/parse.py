"""Parse uploaded trade files into raw rows (TMS-14).

This step only READS a file. It does not decide whether a trade is valid:
that is the validator's job (#17). So:

- A problem with the FILE (empty, wrong type, broken JSON, missing columns,
  a CSV line with the wrong number of values) raises FileParseError with a
  clear message, and nothing is imported.
- A problem with a ROW's values (blank instrument, price "abc", side "HOLD")
  is passed through untouched, so the validator can reject that one row
  with a reason and keep the rest.

Every value comes out as a string, exactly as written in the file (JSON
numbers keep their original digits, null becomes ""). Each row carries its
row_number so rejected rows can point back to the file:
CSV = the line number in the file (header is line 1), JSON = position in the list (from 1).
"""

from __future__ import annotations

import csv
import io
import json
from dataclasses import dataclass, field
from pathlib import Path

REQUIRED_FIELDS: tuple[str, ...] = (
    "trade_id",
    "trade_date",
    "settlement_date",
    "instrument",
    "side",
    "quantity",
    "price",
    "currency",
    "counterparty",
    "trader",
)
# status is optional in a file: a new import is NEW unless the file says otherwise.
OPTIONAL_FIELDS: tuple[str, ...] = ("status",)
KNOWN_FIELDS: tuple[str, ...] = REQUIRED_FIELDS + OPTIONAL_FIELDS

SUPPORTED_FORMATS = {".csv": "CSV", ".json": "JSON"}
MAX_FILE_BYTES = 50 * 1024 * 1024  # 50 MB: well above the 100k-row test file (~9 MB)


class FileParseError(ValueError):
    """The file as a whole cannot be read. The message is safe to show to the user."""


@dataclass(frozen=True)
class RawRow:
    row_number: int
    data: dict[str, str]


@dataclass
class ParsedFile:
    file_name: str
    file_format: str  # "CSV" or "JSON", matching import_runs.file_format
    rows: list[RawRow] = field(default_factory=list)
    ignored_columns: list[str] = field(default_factory=list)

    def __len__(self) -> int:
        return len(self.rows)


def parse_trade_path(path: str | Path) -> ParsedFile:
    """Read a trade file from disk."""
    path = Path(path)
    if not path.is_file():
        raise FileParseError(f"File not found: {path.name}")
    return parse_trade_file(path.read_bytes(), path.name)


def parse_trade_file(content: bytes, file_name: str) -> ParsedFile:
    """Read an uploaded trade file. The extension of file_name decides the format."""
    file_format = _detect_format(file_name)
    if len(content) > MAX_FILE_BYTES:
        raise FileParseError(
            f"File is too large ({len(content) / 1_048_576:.1f} MB). "
            f"The limit is {MAX_FILE_BYTES // 1_048_576} MB."
        )
    text = _decode(content)
    if not text.strip():
        raise FileParseError("File is empty.")

    if file_format == "CSV":
        rows, ignored = _parse_csv(text)
    else:
        rows, ignored = _parse_json(text)

    if not rows:
        raise FileParseError("File has no trade rows.")
    return ParsedFile(file_name, file_format, rows, ignored)


# ---------------------------------------------------------------- helpers


def _detect_format(file_name: str) -> str:
    suffix = Path(file_name).suffix.lower()
    if suffix not in SUPPORTED_FORMATS:
        shown = suffix or "no extension"
        raise FileParseError(f"Unsupported file type ({shown}). Upload a .csv or .json file.")
    return SUPPORTED_FORMATS[suffix]


def _decode(content: bytes) -> str:
    try:
        # utf-8-sig also strips the byte-order mark Excel adds to CSV exports
        return content.decode("utf-8-sig")
    except UnicodeDecodeError as exc:
        raise FileParseError(
            f"File is not UTF-8 text (bad byte at position {exc.start}). "
            "Save it as UTF-8 and upload again."
        ) from None


def _normalise_name(name: str) -> str:
    return name.strip().lower()


def _check_columns(columns: list[str]) -> list[str]:
    """Raise if a required column is missing. Return unknown columns (ignored)."""
    missing = [f for f in REQUIRED_FIELDS if f not in columns]
    if missing:
        raise FileParseError(
            f"Missing column{'s' if len(missing) > 1 else ''}: {', '.join(missing)}"
        )
    return [c for c in columns if c not in KNOWN_FIELDS]


def _clean(value: object) -> str:
    if value is None:
        return ""
    return str(value).strip()


def _parse_csv(text: str) -> tuple[list[RawRow], list[str]]:
    reader = csv.reader(io.StringIO(text, newline=""))
    try:
        header = next(reader)
    except csv.Error as exc:
        raise FileParseError(f"Could not read the CSV header: {exc}") from None

    columns = [_normalise_name(c) for c in header]
    duplicates = sorted({c for c in columns if c and columns.count(c) > 1})
    if duplicates:
        raise FileParseError(f"Duplicate column in header: {', '.join(duplicates)}")
    ignored = _check_columns(columns)

    rows: list[RawRow] = []
    try:
        for values in reader:
            line = reader.line_num
            if not any(v.strip() for v in values):
                continue  # skip blank lines
            if len(values) != len(columns):
                raise FileParseError(
                    f"Line {line} has {len(values)} values, "
                    f"but the header has {len(columns)} columns."
                )
            record = dict(zip(columns, values, strict=True))
            rows.append(RawRow(line, {f: _clean(record.get(f)) for f in KNOWN_FIELDS}))
    except csv.Error as exc:
        raise FileParseError(f"Could not read CSV line {reader.line_num}: {exc}") from None
    return rows, ignored


def _parse_json(text: str) -> tuple[list[RawRow], list[str]]:
    try:
        # parse_float/parse_int=str keep numbers exactly as written (no 0.1 + 0.2 surprises)
        payload = json.loads(text, parse_float=str, parse_int=str)
    except json.JSONDecodeError as exc:
        raise FileParseError(
            f"Invalid JSON at line {exc.lineno}, column {exc.colno}: {exc.msg}."
        ) from None

    # Accept either a list of trades or {"trades": [...]}
    if isinstance(payload, dict) and "trades" in payload:
        payload = payload["trades"]
    if not isinstance(payload, list):
        raise FileParseError('JSON must be a list of trades, or an object with a "trades" list.')

    rows: list[RawRow] = []
    seen_columns: list[str] = []
    for index, item in enumerate(payload, start=1):
        if not isinstance(item, dict):
            raise FileParseError(f"Trade {index} is not a JSON object.")
        record = {_normalise_name(str(k)): v for k, v in item.items()}
        for key in record:
            if key not in seen_columns:
                seen_columns.append(key)
        bad = [k for k, v in record.items() if k in KNOWN_FIELDS and isinstance(v, (dict, list))]
        if bad:
            raise FileParseError(f"Trade {index}: field {bad[0]} must be a single value.")
        # A key missing from one trade is a row problem (the validator rejects it).
        rows.append(RawRow(index, {f: _clean(record.get(f)) for f in KNOWN_FIELDS}))

    if rows:
        _check_columns(seen_columns)
    ignored = [c for c in seen_columns if c not in KNOWN_FIELDS]
    return rows, ignored
