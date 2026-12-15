"""Sample trade data generator (TMS-09).

Writes fake but realistic trade files to sample-data/:

    trades_valid_20.csv     20 rows     quick manual check
    trades_valid_20.json    20 rows     same rows, JSON format
    trades_valid_1k.csv     1,000 rows  normal import
    trades_valid_100k.csv   100,000     k6 performance test (git-ignored, regenerate locally)
    trades_invalid.csv      mixed       one bad row per validation rule + some valid rows

Output is deterministic: a fixed seed and a fixed AS_OF date mean every run gives
byte-identical files, so tests can rely on exact values.

Usage (from the repo root):
    python pipeline/sample_data/generate.py               # all files
    python pipeline/sample_data/generate.py --skip-large  # everything except the 100k file
    python pipeline/sample_data/generate.py --out some/dir

Standard library only — no installs needed.
"""

from __future__ import annotations

import argparse
import csv
import json
import random
from datetime import date, timedelta
from decimal import ROUND_HALF_UP, Decimal
from pathlib import Path

SEED = 42
AS_OF = date(2026, 12, 1)  # valid trade dates fall in the 120 days up to this date
HISTORY_DAYS = 120
FUTURE_DATE = date(2099, 1, 15)  # always in the future, so the invalid row stays invalid

FIELDS = [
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
    "status",
]

# instrument -> (currency, low price, high price, price decimals)
INSTRUMENTS: dict[str, tuple[str, float, float, int]] = {
    "JKH.N0000": ("LKR", 180.0, 210.0, 2),
    "COMB.N0000": ("LKR", 95.0, 130.0, 2),
    "HNB.N0000": ("LKR", 190.0, 260.0, 2),
    "SAMP.N0000": ("LKR", 70.0, 95.0, 2),
    "DIAL.N0000": ("LKR", 10.0, 16.0, 2),
    "CTC.N0000": ("LKR", 1100.0, 1400.0, 2),
    "LOLC.N0000": ("LKR", 400.0, 520.0, 2),
    "HAYL.N0000": ("LKR", 75.0, 105.0, 2),
    "AAPL": ("USD", 180.0, 260.0, 2),
    "MSFT": ("USD", 380.0, 480.0, 2),
    "NVDA": ("USD", 110.0, 180.0, 2),
    "VOD.L": ("GBP", 0.65, 0.90, 4),
}

COUNTERPARTIES = [
    "ABC Securities",
    "Lanka Capital Brokers",
    "Ceylon Equity Partners",
    "Colombo Stock Traders",
    "Harbour Investments",
    "Kandy Asset Management",
    "Global Markets Ltd",
    "Northbridge Securities",
]

TRADERS = ["Nimal", "Kamala", "Ruwan", "Ayesha", "Dilan", "Sanduni", "Tharindu", "Priya"]


def add_business_days(d: date, n: int) -> date:
    """Add n weekdays (settlement convention, e.g. T+2). Public holidays are ignored."""
    while n > 0:
        d += timedelta(days=1)
        if d.weekday() < 5:
            n -= 1
    return d


def random_trade_date(rng: random.Random) -> date:
    """A weekday within HISTORY_DAYS before AS_OF (never after it)."""
    while True:
        d = AS_OF - timedelta(days=rng.randint(0, HISTORY_DAYS))
        if d.weekday() < 5:
            return d


def make_valid_row(rng: random.Random, trade_id: str) -> dict[str, str]:
    instrument = rng.choice(list(INSTRUMENTS))
    currency, low, high, decimals = INSTRUMENTS[instrument]
    trade_date = random_trade_date(rng)
    price = Decimal(str(rng.uniform(low, high))).quantize(
        Decimal(1).scaleb(-decimals), rounding=ROUND_HALF_UP
    )
    quantity = rng.choice([10, 25, 50, 100, 200, 250, 500, 1000, 2000, 5000])
    return {
        "trade_id": trade_id,
        "trade_date": trade_date.isoformat(),
        "settlement_date": add_business_days(trade_date, 2).isoformat(),
        "instrument": instrument,
        "side": rng.choice(["BUY", "SELL"]),
        "quantity": str(quantity),
        "price": str(price),
        "currency": currency,
        "counterparty": rng.choice(COUNTERPARTIES),
        "trader": rng.choice(TRADERS),
        "status": "NEW",
    }


def valid_rows(n: int, seed: int = SEED, prefix: str = "T") -> list[dict[str, str]]:
    rng = random.Random(seed)
    return [make_valid_row(rng, f"{prefix}{i:06d}") for i in range(1, n + 1)]


def invalid_rows(seed: int = SEED) -> list[dict[str, str]]:
    """Known-bad rows (one per rule in pipeline/README.md) mixed with valid ones.

    Every row has a `reason` column: the reject code the pipeline must produce,
    or an empty string for a row that must be accepted.
    """
    good = valid_rows(5, seed=seed + 1, prefix="V")
    rows: list[dict[str, str]] = []

    def bad(n: int, reason: str, **changes: str) -> dict[str, str]:
        rng = random.Random(seed + 100 + n)
        row = make_valid_row(rng, f"X{n:06d}")
        row.update(changes)
        row["reason"] = reason
        return row

    for g in good[:3]:
        rows.append({**g, "reason": ""})

    rows += [
        # duplicate of the first valid row above (same trade_id, otherwise fine)
        {**good[0], "reason": "duplicate_trade_id"},
        bad(
            1,
            "invalid_trade_date",
            trade_date=FUTURE_DATE.isoformat(),
            settlement_date=add_business_days(FUTURE_DATE, 2).isoformat(),
        ),
        bad(2, "invalid_settlement_date", trade_date="2026-11-20", settlement_date="2026-11-18"),
        bad(3, "missing_instrument", instrument=""),
        bad(4, "invalid_side", side="HOLD"),
        bad(5, "non_positive_quantity", quantity="-100"),
        bad(6, "non_positive_price", price="0"),
        bad(7, "invalid_currency", currency="RUPEES"),
        bad(8, "missing_counterparty", counterparty=""),
        bad(9, "missing_trader", trader=""),
        # extra boundary cases for the same rules
        bad(10, "non_positive_quantity", quantity="0"),
        bad(11, "non_positive_price", price="-5.25"),
        bad(12, "invalid_currency", currency="lkr"),
        bad(13, "invalid_trade_date", trade_date=""),
    ]

    for g in good[3:]:
        rows.append({**g, "reason": ""})
    return rows


def write_csv(path: Path, rows: list[dict[str, str]], fields: list[str]) -> None:
    with path.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=fields, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def write_json(path: Path, rows: list[dict[str, str]]) -> None:
    """JSON uses real numbers for quantity and price, like an external system would send."""
    typed = [{**r, "quantity": int(r["quantity"]), "price": float(r["price"])} for r in rows]
    path.write_text(json.dumps(typed, indent=2) + "\n", encoding="utf-8")


def generate(out_dir: Path, skip_large: bool = False) -> list[Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    written: list[Path] = []

    rows_20 = valid_rows(20)
    write_csv(out_dir / "trades_valid_20.csv", rows_20, FIELDS)
    write_json(out_dir / "trades_valid_20.json", rows_20)
    written += [out_dir / "trades_valid_20.csv", out_dir / "trades_valid_20.json"]

    write_csv(out_dir / "trades_valid_1k.csv", valid_rows(1_000), FIELDS)
    written.append(out_dir / "trades_valid_1k.csv")

    if not skip_large:
        write_csv(out_dir / "trades_valid_100k.csv", valid_rows(100_000), FIELDS)
        written.append(out_dir / "trades_valid_100k.csv")

    write_csv(out_dir / "trades_invalid.csv", invalid_rows(), FIELDS + ["reason"])
    written.append(out_dir / "trades_invalid.csv")
    return written


def main() -> None:
    repo_root = Path(__file__).resolve().parents[2]
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument(
        "--out",
        type=Path,
        default=repo_root / "sample-data",
        help="output folder (default: sample-data/)",
    )
    parser.add_argument("--skip-large", action="store_true", help="do not write the 100k-row file")
    args = parser.parse_args()

    for path in generate(args.out, skip_large=args.skip_large):
        with path.open(encoding="utf-8") as f:
            lines = sum(1 for _ in f)
        print(f"wrote {path.name:<24} {path.stat().st_size:>12,} bytes  {lines:>8,} lines")


if __name__ == "__main__":
    main()
