# Server — C# / .NET 10

The TradeFlow backend in C#. In December 2026 it replaced the Python backend (FastAPI,
`shared/` and `pipeline/`) with the same API, error format and reject reason keys, so the
frontend did not change. Why: [ADR-004](../docs/adr/004-backend-in-csharp.md).

```
server/
├── TradeFlow.sln
├── global.json                 # pins the .NET 10 SDK
├── Directory.Build.props       # shared settings: nullable on, warnings are errors
├── src/
│   ├── TradeFlow.Core/         # rules, reject reasons, file reader, validation (no web, no DB)
│   ├── TradeFlow.Data/         # EF Core + PostgreSQL: entities, DbContext, migrations
│   └── TradeFlow.Api/          # ASP.NET Core Web API (replaces FastAPI)
└── tests/
    └── TradeFlow.Tests/        # xUnit (replaces pytest)
```

## Run it

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
cd server
dotnet build
dotnet test
dotnet run --project src/TradeFlow.Api     # http://localhost:8000/health
```

## Tests

```bash
dotnet test                       # everything
docker compose up -d db           # first, for the API tests in tests/TradeFlow.Tests/Postgres
```

The API tests use a separate database, `tradeflow_test`, which is dropped and rebuilt from the
migrations on every run. Without PostgreSQL they are skipped (with the reason shown);
set `REQUIRE_TEST_DB=1` to make them fail instead, as CI does. Use another server with
`TEST_DATABASE_CONNECTION`.

## Database migrations

```bash
dotnet tool install --global dotnet-ef        # once
# after changing an entity: add a migration (never edit one that has been applied)
dotnet ef migrations add <Name> --project src/TradeFlow.Data --startup-project src/TradeFlow.Api
# apply to the local database (docker compose up -d db)
dotnet ef database update --project src/TradeFlow.Data --startup-project src/TradeFlow.Api
```

**Status:** `GET /health` (checks PostgreSQL), `POST /trades`, `GET`/`PUT /trades/{id}` and
`POST /trades/{id}/cancel`; shared validation rules and reject reasons (`TradeFlow.Core/Validation`);
CSV/JSON file reader and import row validation (`TradeFlow.Core/Import`); saving an import —
valid rows, rejected rows with their reason, and the import summary, all in one transaction
(`TradeFlow.Api/Imports/ImportService.cs`, TMS-19); a data quality report per import — 8 checks on
the stored rows, kept with the run and shown by `GET /imports/{id}/quality`
(`TradeFlow.Api/Imports/ImportQualityCheck.cs`, TMS-30); database entities and initial migration
(`TradeFlow.Data`).

## Validation rules

The rules live in `TradeFlow.Core/Validation/TradeRules.cs` and are used by both the API
and the file import (ADR-002). Every failure is a stable reason key (ADR-003), stored in
`rejected_rows.reason_code`, returned by the API and asserted by the tests.

| Rule | Reject reason |
| --- | --- |
| `trade_id` present | `missing_trade_id` |
| `trade_id` unique | `duplicate_trade_id` |
| `trade_date` a valid date, not in the future | `invalid_trade_date` |
| `settlement_date` a valid date on or after `trade_date` | `invalid_settlement_date` |
| `instrument` present | `missing_instrument` |
| `side` is `BUY` or `SELL` | `invalid_side` |
| `quantity` > 0 | `non_positive_quantity` |
| `price` > 0 | `non_positive_price` |
| `currency` is a 3-letter code | `invalid_currency` |
| `counterparty` present | `missing_counterparty` |
| `trader` present | `missing_trader` |

## Trade Audit Logging (TMS-20)

TradeFlow records manual trade changes in the PostgreSQL `audit_log` table.

### Supported Operations

| Operation | Action | Old Values | New Values |
|---|---|---|---|
| Create trade | CREATE | Null | Created trade |
| Amend trade | AMEND | Previous trade | Updated trade |
| Cancel trade | CANCEL | Previous trade | Cancelled trade |

Each audit entry records the trade identifier, action, acting user, UTC timestamp and relevant before/after values.

### Acting-User Identification

For the MVP, the API identifies the acting user through the `X-User` HTTP request header.

- Missing or blank usernames default to `anonymous`.
- Usernames are trimmed and limited to 64 characters.
- The acting user is separate from the trader recorded in the trade.
- The frontend provides a temporary acting-user selector using local storage.

This mechanism is not authenticated and must not be treated as verified user identity. Future authentication will replace this temporary approach. Frontend mutation requests must include the acting-user header when implemented.

### Transaction Integrity

Trade changes and their corresponding audit entries are saved within the same database transaction. If audit logging fails, the trade operation is rolled back.

PostgreSQL row-level locking is used during amendment and cancellation operations to maintain consistent audit history when multiple requests modify the same trade.

Rejected operations do not create successful audit entries. Repeated cancellation requests do not create duplicate cancellation records.

### Testing

The implementation includes 16 PostgreSQL integration tests covering:

- Trade creation, amendment and cancellation audit records.
- Acting-user identification.
- Previous and updated trade values.
- Invalid and duplicate operations.
- Transaction rollback.
- Concurrent amendments.
- Concurrent cancellations.
- Concurrent amendment and cancellation.

Local verification completed on 26 December 2026:

- Backend build: Passed.
- Audit integration tests: 16 passed, 0 failed, 0 skipped.
- Full backend regression tests: 220 passed, 0 failed, 0 skipped.
- Frontend lint and TypeScript validation: Passed.
- Frontend production build: Passed.

### Known Limitations

- Acting-user identity is client-supplied and unauthenticated until authentication is implemented.
- Concurrent request tests verify resulting database states and audit consistency but do not guarantee overlap at the exact database-locking point.
- Row-level locking does not provide client-side stale-update detection.
- Import audit logging is outside the scope of TMS-20.

## TMS-51 — Import Pipeline Boundary

The import pipeline follows the current C# architecture instead of the original Python-based interface.

### Entry point

`ImportService.ImportAsync(byte[] content, string fileName, string importedBy, DateOnly? today = null, CancellationToken cancellationToken = default)`

### Responsibilities

**TradeFlow.Api**

- Owns HTTP handling, database access and transaction management.
- Coordinates import processing and persistence.
- Returns the import result for use by the API endpoints.

**TradeFlow.Core**

- Reads CSV and JSON files.
- Validates trade data using shared validation rules.
- Detects duplicate trade IDs using supplied existing IDs.
- Separates accepted and rejected rows.
- Provides stable rejection reason keys and counts.
- Has no dependency on HTTP or database infrastructure.

### Import result

The import result contains the outcome, import run ID, total rows, accepted count, rejected count, rejected row details, rejection reason counts, error information and quality report when available.

Rejection counts are grouped by the primary stable reason key for each rejected row.

### Transaction and failure handling

- Successful imports save accepted trades and rejected rows within the same database transaction.
- Unreadable files are rejected without creating database records.
- Database saving failures roll back accepted trades and rejected rows.
- A FAILED import history record is retained for traceability, consistent with AC-19.3.
- Data quality checks run after the import transaction commits.

### Known limitations

If a post-commit quality check fails to execute, the imported data remains committed, and the quality report may not be available.

The HTTP upload endpoint and import history endpoint are handled separately under TMS-22.

### Verification

- Import service, validation and quality tests: 34 passed, 0 failed, 0 skipped.
- Backend build passed.
- Whitespace verification passed.
- No database schema changes or migrations required.
- Full backend regression tests: 221 passed, 0 failed, 0 skipped.

## Import API (TMS-22)

### Upload trades

`POST /imports`

Upload a CSV or JSON file using `multipart/form-data`.

The file must be supplied using the `file` field.

Optional header: `X-User` identifies the person performing the import.

The response includes:
- Import run ID
- Import status
- Total rows
- Accepted rows
- Rejected rows
- Rejection reasons

### Import history

`GET /imports`

Returns previous import runs, including filename, format, user, status, accepted and rejected counts, and timestamps.

### Import quality report

`GET /imports/{id}/quality`

Returns the data quality report for a completed import.