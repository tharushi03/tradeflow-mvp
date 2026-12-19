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

**Status:** `/health`; the shared validation rules and reject reasons
(`TradeFlow.Core/Validation`, from `shared/`); the CSV/JSON file reader and import row
validation (`TradeFlow.Core/Import`, from `pipeline/loaders/` and `pipeline/validators/`).
