# ADR-004: The backend is written in C# / .NET

- **Status:** Accepted
- **Date:** 2026-12-20
- **Deciders:** _(add names before merging)_

## Context

The first backend was Python: FastAPI for the API, SQLAlchemy and Alembic for the database,
Pydantic for the schemas, and the shared rules and import pipeline as Python packages
(`shared/`, `pipeline/`). It worked, and it had tests.

We had time before the next milestone and chose to move the backend to C# while the code
was still small (one entity, five endpoints, eleven rules). Later, every new endpoint would
make the move more expensive.

## Decision

**The backend is C# on .NET 10.** It lives in `server/`:

| Python (before) | C# (now) |
| --- | --- |
| FastAPI | ASP.NET Core minimal APIs (`TradeFlow.Api`) |
| `shared/`, `pipeline/` | `TradeFlow.Core` (no web, no database code) |
| SQLAlchemy + Alembic | EF Core + EF migrations (`TradeFlow.Data`) |
| pytest + httpx | xUnit + WebApplicationFactory (`TradeFlow.Tests`) |
| Ruff | `dotnet format` + .NET analyzers, warnings are errors |

The move was one pull request (`chore/csharp-migration`), one commit per part, with three
rules:

1. **The API contract does not change.** Same URLs, same snake_case JSON, same `422` error
   shape, same reject reason keys ([ADR-003](003-stable-reject-reason-codes.md)). The
   frontend works without a change.
2. **The database does not change.** The EF migration creates the same tables, columns,
   constraints and index names as the Alembic one.
3. **The CI job names stay** (`backend`, `frontend`), so branch protection keeps working.

[ADR-001](001-in-process-import-pipeline.md), [ADR-002](002-shared-validation-rules.md)
and [ADR-003](003-stable-reject-reason-codes.md) still hold; only their paths changed.

## Consequences

**Easier**

- The compiler checks types, nulls and unused code before anything runs. With warnings as
  errors, many mistakes fail the build instead of a test, or the demo.
- One project file per part makes the boundaries explicit: `TradeFlow.Core` cannot use the
  database or the web, because it does not reference them.
- EF Core migrations are generated from the C# entities, so the schema and the code cannot
  quietly drift apart.

**Harder**

- Everyone who works on the backend needs the .NET 10 SDK and some C#.
- The sample data generator (`pipeline/sample_data/generate.py`) is still a Python script.
  That is fine: it is a tool, not part of the app. Port it only if it gets in the way.
- Python-only tools in the plan need a .NET choice: FsCheck instead of Hypothesis for
  property-based tests, and Stryker.NET for mutation testing. **Decided (2026-12-23):** Great
  Expectations (#27) is replaced by C# SQL checks: `DataQualitySuite` on the whole trades
  table (`GET /data-quality`) and a report stored with every import (#30). Same language, same
  tests, same CI, and no Python in the backend.

## Related

- [`../../server/README.md`](../../server/README.md) — how to build, run and test the backend
- [ADR-001](001-in-process-import-pipeline.md), [ADR-002](002-shared-validation-rules.md),
  [ADR-003](003-stable-reject-reason-codes.md)
