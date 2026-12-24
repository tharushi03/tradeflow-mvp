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
