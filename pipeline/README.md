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

## Reading files (#14)

```python
from pipeline.loaders import parse_trade_file, FileParseError

parsed = parse_trade_file(uploaded_bytes, "trades.csv")   # or parse_trade_path(path)
parsed.file_format   # "CSV" or "JSON"
parsed.rows          # [RawRow(row_number=2, data={"trade_id": "T1", ...}), ...]
```

- A broken **file** (empty, wrong type, invalid JSON, missing columns, wrong number of
  values on a line) raises `FileParseError` with a message safe to show the user.
- Bad **values** in a row are passed through as strings for the validator (#17) to reject.
- CSV `row_number` is the line in the file (header = 1); JSON is the position in the list.
- JSON can be a list of trades or `{"trades": [...]}`. Numbers keep their exact digits.

**Status:** loaders done (#14). Validation, storage and data quality land with the other issues.
