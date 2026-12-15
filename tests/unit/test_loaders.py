"""Tests for reading CSV and JSON trade files (TMS-14).

Done when: both formats load; a broken file gives a clear error.
"""

from __future__ import annotations

import json
from pathlib import Path

import pytest

from pipeline.loaders import (
    REQUIRED_FIELDS,
    FileParseError,
    parse_trade_file,
    parse_trade_path,
)

SAMPLE = Path(__file__).resolve().parents[2] / "sample-data"
HEADER = ",".join(REQUIRED_FIELDS)
GOOD_LINE = "T1,2026-11-20,2026-11-24,JKH.N0000,BUY,500,195.50,LKR,ABC Securities,Nimal"


def csv_bytes(*lines: str) -> bytes:
    return ("\n".join(lines) + "\n").encode("utf-8")


# ------------------------------------------------------------ both formats load


def test_sample_csv_loads():
    parsed = parse_trade_path(SAMPLE / "trades_valid_20.csv")
    assert parsed.file_format == "CSV"
    assert len(parsed) == 20
    first = parsed.rows[0]
    assert first.row_number == 2  # header is line 1
    assert set(REQUIRED_FIELDS) <= set(first.data)
    assert all(isinstance(v, str) for v in first.data.values())


def test_sample_json_loads_and_matches_csv():
    csv_rows = parse_trade_path(SAMPLE / "trades_valid_20.csv").rows
    json_file = parse_trade_path(SAMPLE / "trades_valid_20.json")
    assert json_file.file_format == "JSON"
    assert len(json_file) == 20
    for c, j in zip(csv_rows, json_file.rows, strict=True):
        assert j.data["trade_id"] == c.data["trade_id"]
        assert j.data["quantity"] == c.data["quantity"]
        assert float(j.data["price"]) == pytest.approx(float(c.data["price"]))


def test_1k_file_loads():
    assert len(parse_trade_path(SAMPLE / "trades_valid_1k.csv")) == 1_000


def test_invalid_rows_are_passed_through_not_rejected():
    """Bad VALUES are the validator's job (#17): the reader keeps every row."""
    parsed = parse_trade_path(SAMPLE / "trades_invalid.csv")
    assert len(parsed) == 19  # 5 valid + 14 known-bad rows
    assert "reason" in parsed.ignored_columns
    sides = {r.data["side"] for r in parsed.rows}
    assert "HOLD" in sides
    assert any(r.data["instrument"] == "" for r in parsed.rows)


def test_status_is_optional_and_extra_columns_ignored():
    parsed = parse_trade_file(csv_bytes(HEADER + ",notes", GOOD_LINE + ",hello"), "t.csv")
    assert parsed.rows[0].data["status"] == ""
    assert "notes" not in parsed.rows[0].data
    assert parsed.ignored_columns == ["notes"]


def test_header_case_spaces_and_excel_bom_are_handled():
    header = "﻿" + ",".join(f" {f.upper()} " for f in REQUIRED_FIELDS)
    parsed = parse_trade_file(csv_bytes(header, GOOD_LINE), "export.CSV")
    assert parsed.rows[0].data["trade_id"] == "T1"


def test_quoted_commas_and_blank_lines():
    line = 'T2,2026-11-20,2026-11-24,JKH.N0000,SELL,10,1.5,LKR,"Smith, Jones & Co",Ruwan'
    parsed = parse_trade_file(csv_bytes(HEADER, GOOD_LINE, "", line), "t.csv")
    assert len(parsed) == 2
    assert parsed.rows[1].data["counterparty"] == "Smith, Jones & Co"
    assert parsed.rows[1].row_number == 4  # blank line 3 skipped, numbering kept


def test_json_keeps_number_digits_and_turns_null_into_blank():
    trade = dict(zip(REQUIRED_FIELDS, GOOD_LINE.split(","), strict=True))
    trade.update(price=195.50, quantity=500, trader=None)
    raw = '{"trades": [' + json.dumps(trade).replace("195.5", "195.50") + "]}"
    row = parse_trade_file(raw.encode(), "t.json").rows[0]
    assert row.data["price"] == "195.50"
    assert row.data["quantity"] == "500"
    assert row.data["trader"] == ""


def test_json_trade_missing_a_key_is_a_row_problem():
    full = dict(zip(REQUIRED_FIELDS, GOOD_LINE.split(","), strict=True))
    partial = {k: v for k, v in full.items() if k != "trader"}
    parsed = parse_trade_file(json.dumps([full, partial]).encode(), "t.json")
    assert parsed.rows[1].data["trader"] == ""


# ------------------------------------------------- a broken file gives a clear error


@pytest.mark.parametrize(
    "content,name,message",
    [
        (b"", "t.csv", "File is empty"),
        (b"  \n\n ", "t.json", "File is empty"),
        (b"a,b", "trades.xlsx", "Unsupported file type (.xlsx)"),
        (b"a,b", "trades", "Unsupported file type (no extension)"),
        (b"\xff\xfe\x00bad", "t.csv", "not UTF-8"),
        (csv_bytes(HEADER), "t.csv", "no trade rows"),
        (b"[]", "t.json", "no trade rows"),
        (
            csv_bytes(HEADER.replace(",trader", ""), GOOD_LINE.rsplit(",", 1)[0]),
            "t.csv",
            "Missing column: trader",
        ),
        (csv_bytes("trade_id,price", "T1,5"), "t.csv", "Missing columns: trade_date"),
        (
            csv_bytes(HEADER + ",price", GOOD_LINE + ",1"),
            "t.csv",
            "Duplicate column in header: price",
        ),
        (csv_bytes(HEADER, GOOD_LINE + ",extra"), "t.csv", "Line 2 has 11 values"),
        (csv_bytes(HEADER, "T1,2026-11-20"), "t.csv", "Line 2 has 2 values"),
        (b'[{"trade_id": "T1",}]', "t.json", "Invalid JSON at line 1"),
        (b'{"trade": []}', "t.json", "must be a list of trades"),
        (b'["T1"]', "t.json", "Trade 1 is not a JSON object"),
        (b'[{"trade_id": "T1"}]', "t.json", "Missing columns: trade_date"),
        (b'[{"trade_id": ["T1", "T2"]}]', "t.json", "field trade_id must be a single value"),
    ],
)
def test_broken_files_give_clear_errors(content, name, message):
    with pytest.raises(FileParseError, match=None) as exc:
        parse_trade_file(content, name)
    assert message in str(exc.value)


def test_missing_path():
    with pytest.raises(FileParseError, match="File not found: nope.csv"):
        parse_trade_path(SAMPLE / "nope.csv")


def test_file_too_large(monkeypatch):
    import pipeline.loaders.parse as parse

    monkeypatch.setattr(parse, "MAX_FILE_BYTES", 10)
    with pytest.raises(FileParseError, match="too large"):
        parse_trade_file(csv_bytes(HEADER, GOOD_LINE), "t.csv")
