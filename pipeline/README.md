# Pipeline — import, validation, data quality

Reads uploaded trade files, checks every row, and splits good rows from bad ones.

| Concern | Detail |
| --- | --- |
| Stack | Python, Pandas, Pydantic, Great Expectations |
| Owner | Tharushi |
| Backlog | #9, #14, #17, #19, #24, #27, #30 |

## Layout

```
pipeline/
├── loaders/            # CSV and JSON readers
├── validators/         # row-level rules and reject reasons
├── quality/            # Great Expectations suites and reports
├── storage/            # write valid rows, rejected rows, import summary
├── sample_data/        # sample-data generator (20 / 1k / 100k rows)
└── tests/              # unit tests for loaders and validators
```

## Flow

```
upload → parse → validate row by row → split valid / rejected
       → persist accepted rows → persist rejected rows + reason
       → write import summary → run data quality checks → report
```

## Validation rules

Every rule must produce a machine-readable reject reason.

| Rule | Reject reason |
| --- | --- |
| `trade_id` present and unique | `duplicate_trade_id` |
| `trade_date` present, not in the future | `invalid_trade_date` |
| `settlement_date` on or after `trade_date` | `invalid_settlement_date` |
| `instrument` present | `missing_instrument` |
| `side` in `BUY` / `SELL` | `invalid_side` |
| `quantity` > 0 | `non_positive_quantity` |
| `price` > 0 | `non_positive_price` |
| `currency` is a 3-letter ISO 4217 code | `invalid_currency` |
| `counterparty` present | `missing_counterparty` |
| `trader` present | `missing_trader` |

**Status: empty skeleton.** Implementation lands with the issues listed above.
