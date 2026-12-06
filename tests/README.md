# Tests

All test suites live here so CI has one predictable place to look.

| Folder | Tool | Scope | Owner | Issue |
| --- | --- | --- | --- | --- |
| `unit/` | Pytest | One function in isolation — e.g. "does the validator reject `quantity = -5`?" | Whoever wrote the code | #24, #25 |
| `api/` | Pytest + HTTPX | The backend from the outside, like a user's app | Zeenath | #26 |
| `e2e/` | Playwright | A robot clicks through the real website | Zeenath | #33 |
| `performance/` | k6 | Many users at once, timed | Zeenath | #34 |

## Conventions

- Every test names the acceptance criterion it traces to.
- Unit and API tests live under `tests/`; a test that needs a database or a browser is not a unit test.
- E2E tests record a trace and a screenshot on failure.
- Coverage is reported in CI. The gate is at least 70% (#24).

**Status: empty skeleton.** Suites land with the issues listed above.
