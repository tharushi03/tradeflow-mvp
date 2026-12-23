"""Real-market sample data from the Colombo Stock Exchange (CSE).

The generator (generate.py) makes up its prices. This script builds a trade file from a
real CSE trading day instead:

    instrument   real CSE symbols (JKH.N0000, COMB.N0000, ...)
    price        the real prices shares changed hands at that day
    quantity     the real number of shares traded at each price
    trade_date   the real trading day; settlement is T+2 business days, as on the CSE
    counterparty a real CSE stockbroker firm (public member list)

Only the trader is made up: who traded is not public. Each row is a plausible
trade at a real price, but not a copy of any one real trade.

Usage (from the repo root; needs internet):
    python pipeline/sample_data/fetch_cse.py                  # fetch today's session and build the CSV
    python pipeline/sample_data/fetch_cse.py --max 1000       # at most 1,000 trades
    python pipeline/sample_data/fetch_cse.py --from sample-data/cse/snapshot_2026-12-22.json
                                                              # rebuild from a saved snapshot, offline

Writes:
    sample-data/cse/snapshot_<date>.json   the raw day, so the CSV can be rebuilt the same way
    sample-data/cse_trades_<date>.csv      the trade file, same columns as trades_valid_*.csv

Both are git-ignored: the data belongs to the CSE, so each person fetches their own copy.
Run it after the market closes (2:30 pm Colombo time) for the full day.
The CSE API is the one its own website uses; it is not an official public API and may change.

Standard library only: no installs needed.
"""

from __future__ import annotations

import argparse
import csv
import json
import random
import sys
import urllib.error
import urllib.request
from datetime import date, datetime, timedelta, timezone
from decimal import Decimal
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from generate import FIELDS, SEED, TRADERS, add_business_days  # noqa: E402

API = "https://www.cse.lk/api/"
COLOMBO = timezone(timedelta(hours=5, minutes=30))
HEADERS = {
    "User-Agent": "Mozilla/5.0 (TradeFlow sample data; student project)",
    "Accept": "application/json",
    "Origin": "https://www.cse.lk",
    "Referer": "https://www.cse.lk/",
}
REPO = Path(__file__).resolve().parents[2]
OUT_DIR = REPO / "sample-data"


# ------------------------------------------------------------------ fetching


def call(path: str, post: bool) -> dict:
    """One CSE API call. The market endpoints are POST with an empty body; the member lists are GET."""
    headers = dict(HEADERS)
    data = None
    if post:
        headers["Content-Type"] = "application/x-www-form-urlencoded"
        data = b""
    request = urllib.request.Request(API + path, data=data, headers=headers, method="POST" if post else "GET")
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.load(response)
    except (urllib.error.URLError, TimeoutError, json.JSONDecodeError) as error:
        sys.exit(f"Could not read {API + path}: {error}. Check your internet connection and try again.")


def fetch_snapshot() -> dict:
    """Today's (or the last) trading session: prices per share, executions per price, broker names."""
    summary = call("tradeSummary", post=True).get("reqTradeSummery") or []
    executions = call("detailedTrades", post=True).get("reqDetailTrades") or []
    brokers = [*call("members", post=False).get("content", []), *call("tradingMembers", post=False).get("content", [])]

    if not summary or not executions:
        sys.exit("The CSE returned no trades. The market may not have opened yet today; try after 10:30 am.")

    last_trade_ms = max(s["lastTradedTime"] for s in summary if s.get("lastTradedTime"))
    session = datetime.fromtimestamp(last_trade_ms / 1000, COLOMBO).date()

    return {
        "source": "Colombo Stock Exchange, www.cse.lk (tradeSummary, detailedTrades, members, tradingMembers)",
        "fetched_at": datetime.now(COLOMBO).isoformat(timespec="seconds"),
        "session_date": session.isoformat(),
        "securities": [
            {
                "symbol": s["symbol"],
                "name": " ".join(s["name"].split()),
                "previous_close": s["previousClose"],
                "open": s["open"],
                "high": s["high"],
                "low": s["low"],
                "last_price": s["price"],
                "trades": s["tradevolume"],
                "share_volume": s["sharevolume"],
            }
            for s in summary
        ],
        # One entry per symbol and price: how many shares and how many trades went through at it.
        "executions": [
            {"symbol": e["symbol"], "price": e["price"], "qty": e["qty"], "trades": e["trades"]}
            for e in executions
            if e.get("qty") and e.get("price")
        ],
        # Firm names only. The contact people, phone numbers and emails are left out on purpose.
        "brokers": sorted({" ".join(b["companyName"].split()) for b in brokers if b.get("companyName")}),
    }


# ------------------------------------------------------------------ building


def split_quantity(rng: random.Random, total: int, parts: int) -> list[int]:
    """Split `total` shares into `parts` trades, each at least 1 share."""
    parts = max(1, min(parts, total))
    if parts == 1:
        return [total]
    cuts = sorted(rng.sample(range(1, total), parts - 1))
    return [b - a for a, b in zip([0, *cuts], [*cuts, total])]


def price_text(value: float) -> str:
    """CSE prices to two decimals, as text: 19.5 -> 19.50, 2702.75 -> 2702.75."""
    return f"{Decimal(str(value)):.2f}"


def build_trades(snapshot: dict, max_rows: int | None = None, seed: int = SEED) -> list[dict[str, str]]:
    rng = random.Random(seed)
    session = date.fromisoformat(snapshot["session_date"])
    settlement = add_business_days(session, 2)
    brokers = snapshot["brokers"] or ["CSE Member Firm"]
    prefix = "CSE" + session.strftime("%Y%m%d")

    rows: list[dict[str, str]] = []
    for execution in snapshot["executions"]:
        for quantity in split_quantity(rng, int(execution["qty"]), int(execution["trades"])):
            rows.append(
                {
                    "trade_id": f"{prefix}-{len(rows) + 1:06d}",
                    "trade_date": session.isoformat(),
                    "settlement_date": settlement.isoformat(),
                    "instrument": execution["symbol"],
                    "side": rng.choice(["BUY", "SELL"]),
                    "quantity": str(quantity),
                    "price": price_text(execution["price"]),
                    "currency": "LKR",
                    "counterparty": rng.choice(brokers),
                    "trader": rng.choice(TRADERS),
                    "status": "NEW",
                }
            )

    if max_rows is not None and len(rows) > max_rows:
        rows = sorted(rng.sample(rows, max_rows), key=lambda r: r["trade_id"])
        for number, row in enumerate(rows, start=1):  # keep the IDs continuous
            row["trade_id"] = f"{prefix}-{number:06d}"
    return rows


def write_csv(path: Path, rows: list[dict[str, str]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=FIELDS, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--from", dest="snapshot", type=Path, help="build from a saved snapshot instead of fetching")
    parser.add_argument("--max", type=int, help="keep at most this many trades")
    parser.add_argument("--out", type=Path, default=OUT_DIR, help="output folder (default: sample-data/)")
    args = parser.parse_args()

    if args.snapshot:
        snapshot = json.loads(args.snapshot.read_text(encoding="utf-8"))
    else:
        snapshot = fetch_snapshot()
        snapshot_path = args.out / "cse" / f"snapshot_{snapshot['session_date']}.json"
        snapshot_path.parent.mkdir(parents=True, exist_ok=True)
        snapshot_path.write_text(json.dumps(snapshot, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
        print(f"Saved {snapshot_path.relative_to(REPO) if snapshot_path.is_relative_to(REPO) else snapshot_path}")

    rows = build_trades(snapshot, args.max)
    csv_path = args.out / f"cse_trades_{snapshot['session_date']}.csv"
    write_csv(csv_path, rows)

    symbols = len({r["instrument"] for r in rows})
    print(
        f"Wrote {len(rows):,} trades in {symbols} CSE shares, {len(snapshot['brokers'])} brokers, "
        f"session {snapshot['session_date']} -> {csv_path.relative_to(REPO) if csv_path.is_relative_to(REPO) else csv_path}"
    )


if __name__ == "__main__":
    main()
