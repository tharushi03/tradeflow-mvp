# Server — C# / .NET 10

The TradeFlow backend in C#. It replaces the Python code in `backend/`, `shared/` and
`pipeline/`, which is ported here one commit at a time and removed at the end.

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
CSV/JSON file reader and import row validation (`TradeFlow.Core/Import`); database entities and
initial migration (`TradeFlow.Data`).
