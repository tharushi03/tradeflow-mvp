# Tests

The browser and load tests live here. The backend unit and API tests are C# and live next
to the code, in `server/tests/` — run them with `dotnet test` from `server/`.

| Folder | Tool | Scope | Owner | Issue |
| --- | --- | --- | --- | --- |
| `../server/tests/TradeFlow.Tests` | xUnit | **Unit:** one function in isolation — e.g. "does the validator reject `quantity = -5`?" | Whoever wrote the code | #24, #25 |
| `../server/tests/TradeFlow.Tests/Postgres` | xUnit + WebApplicationFactory | **API:** the backend from the outside, against a real PostgreSQL | Zeenath | #26 |
| `e2e/` | Playwright | A robot clicks through the real website | Zeenath | #33 |
| `performance/` | k6 | Many users at once, timed | Zeenath | #34 |

## Conventions

- Every test names the acceptance criterion it traces to.
- A test that needs a database or a browser is not a unit test. Backend tests that need
  PostgreSQL go in `server/tests/TradeFlow.Tests/Postgres`.
- E2E tests record a trace and a screenshot on failure.
- Coverage is reported in CI. The gate is at least 70% (#24).

**Status:** backend unit and API tests done (C#). E2E and performance land with their issues.
