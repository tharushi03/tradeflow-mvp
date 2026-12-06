# Backend — FastAPI trade API

The REST API that owns the trade lifecycle: create, read, update and cancel.

| Concern | Detail |
| --- | --- |
| Stack | Python 3.11+, FastAPI, Pydantic, SQLAlchemy, Alembic |
| Owner | Deshani (trade API), Tharushi (schema, migrations) |
| Backlog | #12, #13, #16, #20, #22 |

## Layout

```
backend/
├── app/
│   ├── main.py          # FastAPI application factory
│   ├── api/routes/      # HTTP routers: trades, imports
│   ├── models/          # SQLAlchemy models
│   ├── schemas/         # Pydantic request/response models
│   ├── services/        # business logic
│   └── core/            # config, logging, security
├── alembic.ini
├── pyproject.toml       # Ruff, pytest, dependencies
└── tests/               # unit + API tests for backend code
```

## Endpoints

| Method | Path | Purpose | Issue |
| --- | --- | --- | --- |
| POST | `/trades` | Create a trade | #12 |
| GET | `/trades` | List trades with search, filter, pagination | #13 |
| GET | `/trades/{trade_id}` | Fetch one trade | #16 |
| PUT | `/trades/{trade_id}` | Amend a trade | #16 |
| POST | `/trades/{trade_id}/cancel` | Cancel a trade (never a delete) | #16 |
| POST | `/imports` | Upload a CSV/JSON file and run the pipeline | #22 |
| GET | `/imports` | Import history | #22 |
| GET | `/health` | Liveness / readiness probe | #7 |
| GET | `/metrics` | Prometheus metrics | #31 |

## Rules

- Cancelled trades keep `status = CANCELLED`. Nothing is ever hard-deleted.
- Every create, amend and cancel writes an `audit_log` row.
- Validation errors return `422` with field-level detail.

**Status: empty skeleton.** Implementation lands with the issues listed above.
