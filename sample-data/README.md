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
[`../pipeline/README.md`](../pipeline/README.md): duplicate `trade_id`, a future
`trade_date`, a `settlement_date` before `trade_date`, a missing `instrument`, an invalid
`side`, a negative `quantity`, a zero `price`, a bad `currency` code, a missing
`counterparty` and a missing `trader`.

Each bad row needs a `reason` column so a test can assert the correct rule fired.

**Status: empty skeleton.** The generator and files land with #9.
