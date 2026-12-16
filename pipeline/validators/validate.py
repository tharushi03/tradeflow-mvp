"""Row validation for imports (TMS-17).

Takes the rows the file reader produced (#14), checks each one against the shared
rules (shared/, ADR-002) and splits them into valid rows and rejected rows.
Every rejected row keeps its row number and the reason keys (ADR-003), so the import
page can show exactly which line failed and why. Saving the result is #19.

    parsed = parse_trade_file(content, "trades.csv")
    result = validate_file(parsed, existing_ids=ids_already_in_db)
    result.valid      # rows to insert into trades
    result.rejected   # rows to insert into rejected_rows

Duplicates: the first time a trade_id appears is kept and every later copy is
rejected as duplicate_trade_id. An ID already in the database (existing_ids) is a
duplicate the first time too.
"""

from __future__ import annotations

from collections.abc import Iterable, Sequence
from dataclasses import dataclass, field
from datetime import date

from pipeline.loaders import ParsedFile, RawRow
from shared import MESSAGES, RejectReason, duplicate_trade_ids, validate_row


@dataclass(frozen=True)
class RejectedRow:
    """One input row that failed at least one rule."""

    row_number: int
    data: dict[str, str]
    reasons: tuple[RejectReason, ...]

    @property
    def reason(self) -> RejectReason:
        """The main reason: the first rule broken, in field order. Stored as reason_code."""
        return self.reasons[0]

    @property
    def detail(self) -> str:
        """Readable text for every rule broken. Stored as reason_detail."""
        return " ".join(MESSAGES[r] for r in self.reasons)


@dataclass
class ValidationResult:
    valid: list[RawRow] = field(default_factory=list)
    rejected: list[RejectedRow] = field(default_factory=list)

    @property
    def total(self) -> int:
        return len(self.valid) + len(self.rejected)

    def count_by_reason(self) -> dict[str, int]:
        """How many rows were rejected for each main reason, for the import summary."""
        counts: dict[str, int] = {}
        for row in self.rejected:
            counts[str(row.reason)] = counts.get(str(row.reason), 0) + 1
        return dict(sorted(counts.items()))


def validate_rows(
    rows: Sequence[RawRow],
    existing_ids: Iterable[str] = (),
    today: date | None = None,
) -> ValidationResult:
    """Split rows into valid and rejected. Rows keep their original order."""
    duplicates = set(duplicate_trade_ids((r.data for r in rows), existing_ids))
    result = ValidationResult()
    for position, row in enumerate(rows):
        reasons = list(validate_row(row.data, today))
        if position in duplicates:
            reasons.append(RejectReason.DUPLICATE_TRADE_ID)
        if reasons:
            result.rejected.append(RejectedRow(row.row_number, row.data, tuple(reasons)))
        else:
            result.valid.append(row)
    return result


def validate_file(
    parsed: ParsedFile,
    existing_ids: Iterable[str] = (),
    today: date | None = None,
) -> ValidationResult:
    """Validate every row of a file the reader has already parsed."""
    return validate_rows(parsed.rows, existing_ids, today)
