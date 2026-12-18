"""Tests for import row validation (TMS-17).

Done when: every rule in the plan is enforced; each reject has a reason.
"""

from __future__ import annotations

from datetime import date
from pathlib import Path

from pipeline.loaders import RawRow, parse_trade_path
from pipeline.validators import validate_file, validate_rows
from shared import RejectReason

SAMPLE = Path(__file__).resolve().parents[2] / "sample-data"
TODAY = date(2026, 12, 1)  # the sample-data generator's AS_OF date

GOOD = {
    "trade_id": "T1",
    "trade_date": "2026-11-20",
    "settlement_date": "2026-11-24",
    "instrument": "JKH.N0000",
    "side": "BUY",
    "quantity": "500",
    "price": "195.50",
    "currency": "LKR",
    "counterparty": "ABC Securities",
    "trader": "Nimal",
    "status": "",
}


def row(n: int, **changes) -> RawRow:
    return RawRow(n, {**GOOD, **changes})


# ------------------------------------------------------------------ the sample files


def test_invalid_sample_file_splits_5_valid_and_14_rejected():
    result = validate_file(parse_trade_path(SAMPLE / "trades_invalid.csv"), today=TODAY)
    assert result.total == 19
    assert len(result.valid) == 5
    assert len(result.rejected) == 14


def test_every_rejected_row_has_the_expected_reason():
    """The sample file's own `reason` column says which rule each row must break."""
    import csv

    with (SAMPLE / "trades_invalid.csv").open(encoding="utf-8", newline="") as f:
        expected = {i + 2: r["reason"] for i, r in enumerate(csv.DictReader(f))}

    result = validate_file(parse_trade_path(SAMPLE / "trades_invalid.csv"), today=TODAY)
    for rejected in result.rejected:
        assert [str(r) for r in rejected.reasons] == [expected[rejected.row_number]]
    for valid in result.valid:
        assert expected[valid.row_number] == ""


def test_all_ten_rules_are_enforced_by_the_sample_file():
    result = validate_file(parse_trade_path(SAMPLE / "trades_invalid.csv"), today=TODAY)
    seen = {str(r.reason) for r in result.rejected}
    assert seen == {
        "duplicate_trade_id",
        "invalid_trade_date",
        "invalid_settlement_date",
        "missing_instrument",
        "invalid_side",
        "non_positive_quantity",
        "non_positive_price",
        "invalid_currency",
        "missing_counterparty",
        "missing_trader",
    }


def test_valid_files_have_no_rejects():
    for name in ("trades_valid_20.csv", "trades_valid_20.json", "trades_valid_1k.csv"):
        result = validate_file(parse_trade_path(SAMPLE / name), today=TODAY)
        assert result.rejected == [], name


# ------------------------------------------------------------------ behaviour


def test_row_numbers_and_order_are_kept():
    rows = [row(2, trade_id="A"), row(3, trade_id="B", side="HOLD"), row(4, trade_id="C")]
    result = validate_rows(rows, today=TODAY)
    assert [r.row_number for r in result.valid] == [2, 4]
    assert result.rejected[0].row_number == 3
    assert result.rejected[0].data["side"] == "HOLD"


def test_duplicate_keeps_first_copy():
    result = validate_rows([row(2), row(3), row(4)], today=TODAY)
    assert [r.row_number for r in result.valid] == [2]
    assert [r.reason for r in result.rejected] == [RejectReason.DUPLICATE_TRADE_ID] * 2


def test_ids_already_in_the_database_are_duplicates():
    result = validate_rows([row(2, trade_id="OLD"), row(3, trade_id="NEW")], {"OLD"}, TODAY)
    assert [r.row_number for r in result.valid] == [3]
    assert result.rejected[0].reason == RejectReason.DUPLICATE_TRADE_ID


def test_a_row_breaking_several_rules_lists_them_all():
    bad = row(2, side="X", price="0")
    rejected = validate_rows([bad, row(3, trade_id="T1")], today=TODAY).rejected
    assert rejected[0].reasons == (RejectReason.INVALID_SIDE, RejectReason.NON_POSITIVE_PRICE)
    assert rejected[0].reason == RejectReason.INVALID_SIDE  # main reason: first in field order
    assert "BUY or SELL" in rejected[0].detail and "Price" in rejected[0].detail
    # the second row repeats T1, which first appeared in the bad row
    assert rejected[1].reasons == (RejectReason.DUPLICATE_TRADE_ID,)


def test_count_by_reason_for_the_import_summary():
    rows = [row(2, trade_id="A", side="X"), row(3, trade_id="B", side="Y"), row(4, trade_id="C")]
    result = validate_rows(rows, today=TODAY)
    assert result.count_by_reason() == {"invalid_side": 2}


def test_empty_input():
    result = validate_rows([], today=TODAY)
    assert result.total == 0 and result.valid == [] and result.rejected == []
