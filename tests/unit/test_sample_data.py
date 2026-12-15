"""Tests for the sample data generator (TMS-09).

Generates into a temp folder, then checks row counts, that every valid row obeys every
rule in pipeline/README.md, that the invalid file covers every reject reason, and that
the output is deterministic.

Run: pytest tests/unit/test_sample_data.py
"""

from __future__ import annotations

import csv
import importlib.util
import json
import re
from datetime import date
from pathlib import Path

import pytest

REPO_ROOT = Path(__file__).resolve().parents[2]
_spec = importlib.util.spec_from_file_location(
    "generate", REPO_ROOT / "pipeline" / "sample_data" / "generate.py"
)
gen = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(gen)

ALL_REASONS = {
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


def rule_violations(row: dict[str, str]) -> list[str]:
    """Row-level rules (everything except duplicate_trade_id, which needs the whole file)."""
    errors = []
    try:
        td = date.fromisoformat(row["trade_date"])
        if td > gen.AS_OF:
            errors.append("invalid_trade_date")
    except ValueError:
        errors.append("invalid_trade_date")
        td = None
    if td and row["settlement_date"] and date.fromisoformat(row["settlement_date"]) < td:
        errors.append("invalid_settlement_date")
    if not row["instrument"]:
        errors.append("missing_instrument")
    if row["side"] not in ("BUY", "SELL"):
        errors.append("invalid_side")
    if float(row["quantity"]) <= 0:
        errors.append("non_positive_quantity")
    if float(row["price"]) <= 0:
        errors.append("non_positive_price")
    if not re.fullmatch(r"[A-Z]{3}", row["currency"]):
        errors.append("invalid_currency")
    if not row["counterparty"]:
        errors.append("missing_counterparty")
    if not row["trader"]:
        errors.append("missing_trader")
    return errors


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open(encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))


@pytest.fixture(scope="module")
def out_dir(tmp_path_factory) -> Path:
    d = tmp_path_factory.mktemp("sample-data")
    gen.generate(d, skip_large=True)  # 100k checked separately via valid_rows()
    return d


@pytest.mark.parametrize(
    "name,count",
    [
        ("trades_valid_20.csv", 20),
        ("trades_valid_1k.csv", 1_000),
    ],
)
def test_valid_csv_counts_and_rules(out_dir, name, count):
    rows = read_csv(out_dir / name)
    assert len(rows) == count
    assert list(rows[0].keys()) == gen.FIELDS
    assert len({r["trade_id"] for r in rows}) == count, "trade_id must be unique"
    for r in rows:
        assert rule_violations(r) == [], f"{r['trade_id']} breaks a rule"
        assert r["status"] == "NEW"
        assert gen.INSTRUMENTS[r["instrument"]][0] == r["currency"]


def test_json_matches_csv(out_dir):
    csv_rows = read_csv(out_dir / "trades_valid_20.csv")
    json_rows = json.loads((out_dir / "trades_valid_20.json").read_text(encoding="utf-8"))
    assert len(json_rows) == 20
    for c, j in zip(csv_rows, json_rows, strict=True):
        assert j["trade_id"] == c["trade_id"]
        assert j["quantity"] == int(c["quantity"])
        assert j["price"] == pytest.approx(float(c["price"]))


def test_100k_rows_are_valid_and_unique():
    rows = gen.valid_rows(100_000)
    assert len(rows) == 100_000
    assert len({r["trade_id"] for r in rows}) == 100_000
    assert all(not rule_violations(r) for r in rows[::997])  # spot-check ~100 rows


def test_invalid_file_covers_every_reason(out_dir):
    rows = read_csv(out_dir / "trades_invalid.csv")
    reasons = {r["reason"] for r in rows if r["reason"]}
    assert reasons == ALL_REASONS
    assert any(r["reason"] == "" for r in rows), "should also contain valid rows"


def test_each_bad_row_breaks_exactly_its_stated_rule(out_dir):
    rows = read_csv(out_dir / "trades_invalid.csv")
    seen: set[str] = set()
    for r in rows:
        if r["reason"] == "duplicate_trade_id":
            assert r["trade_id"] in seen
            assert rule_violations(r) == []
        elif r["reason"]:
            assert rule_violations(r) == [r["reason"]], r
        else:
            assert rule_violations(r) == [] and r["trade_id"] not in seen
        seen.add(r["trade_id"])


def test_output_is_deterministic(tmp_path, out_dir):
    gen.generate(tmp_path, skip_large=True)
    for f in out_dir.iterdir():
        assert (tmp_path / f.name).read_bytes() == f.read_bytes(), f.name
