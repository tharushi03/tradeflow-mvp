# Sample data

Generated trade files used to test the import pipeline. All of it is fake — real companies
keep their trades private — but it is realistic: correct currency codes, plausible prices,
settlement dates a few days after the trade date.

| Concern | Detail |
| --- | --- |
| Owner | Tharushi |
| Backlog | #9, #34 |

## Files to be generated

| File | Rows | Purpose |
| --- | --- | --- |
| `trades_valid_20.csv` | 20 | Smallest valid file, quick manual check |
| `trades_valid_1k.csv` | 1,000 | Normal import |
| `trades_valid_100k.csv` | 100,000 | k6 performance test |
| `trades_valid_20.json` | 20 | Same data in JSON format |
| `trades_invalid.csv` | mixed | Known-bad rows, one per validation rule |

## Known-bad rows

`trades_invalid.csv` must contain, at least, one row that breaks each rule in
[`../server/README.md`](../server/README.md#validation-rules): duplicate `trade_id`, a future
`trade_date`, a `settlement_date` before `trade_date`, a missing `instrument`, an invalid
`side`, a negative `quantity`, a zero `price`, a bad `currency` code, a missing
`counterparty` and a missing `trader`.

Each bad row needs a `reason` column so a test can assert the correct rule fired.

## Real market data (optional)

`trades_valid_*.csv` use made-up prices. For data that looks like a real trading day, build a
file from the **Colombo Stock Exchange** instead:

```bash
python pipeline/sample_data/fetch_cse.py              # needs internet; best after 2:30 pm Colombo time
python pipeline/sample_data/fetch_cse.py --max 1000   # at most 1,000 trades
```

This writes `cse_trades_<date>.csv` (same columns as the other files) and a raw snapshot in
`cse/`, both git-ignored.

| Column | Where it comes from |
| --- | --- |
| `instrument` | Real CSE symbols that traded that day (around 280) |
| `price`, `quantity` | Real: the prices shares changed hands at, and the shares traded at each price |
| `trade_date` | The real trading day; `settlement_date` is T+2 business days (holidays are not skipped) |
| `counterparty` | A real CSE stockbroker firm, from the public member list |
| `side`, `trader` | Made up, because who bought and sold is not public |

The totals per share and price match the CSE's own figures. Each row is a plausible trade at a real
price, not a copy of one real trade. The tests keep using the generated files above, because
their values never change.

To rebuild the CSV offline from a saved day:
`python pipeline/sample_data/fetch_cse.py --from sample-data/cse/snapshot_<date>.json`

## Regenerating

```bash
python pipeline/sample_data/generate.py               # all files
python pipeline/sample_data/generate.py --skip-large  # skip the 100k file
```

The generator uses a fixed seed and a fixed as-of date (`2026-12-01`), so every run produces
byte-identical files. Valid trade dates fall in the 120 days up to that date; settlement is
T+2 business days. In `trades_invalid.csv`, an empty `reason` means the row must be accepted.

`trades_valid_100k.csv` (~9 MB) is git-ignored — generate it locally before running k6.

Tests: the C# tests in `server/tests/TradeFlow.Tests` read these files (`dotnet test` from `server/`).

**Status: done (#9).**
