"""Tests for the shared validation rules (ADR-002, ADR-003)."""

from __future__ import annotations

import csv
from datetime import date
from decimal import Decimal
from pathlib import Path

import pytest
from pydantic import ValidationError

from shared import MESSAGES, RejectReason, duplicate_trade_ids, validate_row
from shared.models import TradeIn
from shared.reasons import FIELD_OF

SAMPLE = Path(__file__).resolve().parents[2] / "sample-data"
TODAY = date(2026, 12, 1)  # same as the sample-data generator's AS_OF

GOOD = {
    "trade_id": "T1001",
    "trade_date": "2026-11-20",
    "settlement_date": "2026-11-24",
    "instrument": "JKH.N0000",
    "side": "BUY",
    "quantity": "500",
    "price": "195.50",
    "currency": "LKR",
    "counterparty": "ABC Securities",
    "trader": "Nimal",
}


def with_(**changes):
    return {**GOOD, **changes}


def read(name: str) -> list[dict[str, str]]:
    with (SAMPLE / name).open(encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))


# ------------------------------------------------------------------ the reason keys


def test_every_reason_has_a_message_and_a_field():
    for reason in RejectReason:
        assert MESSAGES[reason]
        assert FIELD_OF[reason]


def test_reason_keys_are_stable_strings():
    assert RejectReason.NON_POSITIVE_PRICE == "non_positive_price"
    assert str(RejectReason.INVALID_SIDE) == "invalid_side"


# ------------------------------------------------------------------ each rule


def test_good_trade_passes():
    assert validate_row(GOOD, TODAY) == []


@pytest.mark.parametrize(
    "changes,reason",
    [
        ({"trade_id": ""}, "missing_trade_id"),
        ({"trade_id": "   "}, "missing_trade_id"),
        ({"trade_date": ""}, "invalid_trade_date"),
        ({"trade_date": "2026-12-02", "settlement_date": ""}, "invalid_trade_date"),  # tomorrow
        ({"trade_date": "20/11/2026"}, "invalid_trade_date"),
        ({"trade_date": "2026-02-30"}, "invalid_trade_date"),
        ({"settlement_date": "2026-11-19"}, "invalid_settlement_date"),
        ({"settlement_date": "soon"}, "invalid_settlement_date"),
        ({"instrument": ""}, "missing_instrument"),
        ({"side": "HOLD"}, "invalid_side"),
        ({"side": "buy"}, "invalid_side"),
        ({"quantity": "0"}, "non_positive_quantity"),
        ({"quantity": "-100"}, "non_positive_quantity"),
        ({"quantity": "abc"}, "non_positive_quantity"),
        ({"quantity": "NaN"}, "non_positive_quantity"),
        ({"price": "0"}, "non_positive_price"),
        ({"price": "-5.25"}, "non_positive_price"),
        ({"price": "Infinity"}, "non_positive_price"),
        ({"currency": "lkr"}, "invalid_currency"),
        ({"currency": "RUPEES"}, "invalid_currency"),
        ({"currency": "LK"}, "invalid_currency"),
        ({"counterparty": ""}, "missing_counterparty"),
        ({"trader": None}, "missing_trader"),
    ],
)
def test_each_rule(changes, reason):
    assert validate_row(with_(**changes), TODAY) == [reason]


@pytest.mark.parametrize(
    "changes",
    [
        {"trade_date": "2026-12-01", "settlement_date": ""},  # today is allowed
        {"settlement_date": "2026-11-20"},  # same day as trade date
        {"settlement_date": ""},  # optional
        {"quantity": "0.0001", "price": "0.0001"},
        {"quantity": 500, "price": Decimal("195.50")},  # typed values from the API
        {"trade_date": date(2026, 11, 20), "settlement_date": date(2026, 11, 24)},
    ],
)
def test_boundaries_that_are_valid(changes):
    assert validate_row(with_(**changes), TODAY) == []


def test_all_broken_rules_are_reported_in_field_order():
    bad = with_(trade_id="", side="X", price="0", trader="")
    assert validate_row(bad, TODAY) == [
        "missing_trade_id",
        "invalid_side",
        "non_positive_price",
        "missing_trader",
    ]


def test_default_today_rejects_far_future():
    assert validate_row(with_(trade_date="2099-01-15", settlement_date="")) == [
        "invalid_trade_date"
    ]


# ------------------------------------------------------------------ duplicates


def test_duplicates_keep_the_first_copy():
    rows = [{"trade_id": "A"}, {"trade_id": "B"}, {"trade_id": "A"}, {"trade_id": " A "}]
    assert duplicate_trade_ids(rows) == [2, 3]


def test_duplicates_against_existing_database_ids():
    rows = [{"trade_id": "A"}, {"trade_id": "C"}]
    assert duplicate_trade_ids(rows, existing_ids={"C"}) == [1]


def test_blank_ids_are_not_counted_as_duplicates():
    assert duplicate_trade_ids([{"trade_id": ""}, {"trade_id": ""}]) == []


# ------------------------------------------------------------------ the sample files


def test_valid_sample_files_pass_every_rule():
    for name in ("trades_valid_20.csv", "trades_valid_1k.csv"):
        rows = read(name)
        assert all(validate_row(r, TODAY) == [] for r in rows), name
        assert duplicate_trade_ids(rows) == []


def test_invalid_sample_file_gets_exactly_the_expected_reason():
    """trades_invalid.csv says in its `reason` column which rule each row must break."""
    rows = read("trades_invalid.csv")
    duplicates = set(duplicate_trade_ids(rows))
    for position, row in enumerate(rows):
        found = [str(r) for r in validate_row(row, TODAY)]
        if position in duplicates:
            found.append("duplicate_trade_id")
        expected = [row["reason"]] if row["reason"] else []
        assert found == expected, (row["trade_id"], found, expected)


# ------------------------------------------------------------------ the Pydantic model


def test_model_accepts_a_good_trade_and_types_it():
    trade = TradeIn.model_validate(with_(settlement_date=""))
    assert trade.price == Decimal("195.50")
    assert trade.trade_date == date(2026, 11, 20)
    assert trade.settlement_date is None


def test_model_errors_are_field_level_with_the_reason_key():
    with pytest.raises(ValidationError) as exc:
        TradeIn.model_validate(with_(price="0", side="HOLD"))
    errors = {(e["loc"][0], e["type"]) for e in exc.value.errors()}
    assert errors == {("price", "non_positive_price"), ("side", "invalid_side")}
    assert exc.value.errors()[0]["msg"] in MESSAGES.values()
