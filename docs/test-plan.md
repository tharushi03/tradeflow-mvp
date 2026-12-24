# Test plan

What we test, how, with which tools, and when a story, a sprint and the demo count as ready.
This is the one-page plan (TMS-05). The detail behind each level and technique is in
[`test-strategy.md`](test-strategy.md); the cases themselves are in
[`test-cases.md`](test-cases.md).

| | |
| --- | --- |
| **Owner** | Zeenath (QA Engineer) |
| **Contributors** | Tharushi (pipeline and data), Deshani (API and UI) |
| **Acceptance criteria from** | Chamal (Product Owner), in [`acceptance-criteria.md`](acceptance-criteria.md) |
| **Backlog** | #5 |
| **Status** | Agreed for Sprint 1 and Sprint 2; reviewed at each sprint review |

## 1. Purpose

Prove, before the demo, that TradeFlow records trades correctly, rejects bad data with the
right reason, and keeps working under realistic load, and stop any change that breaks this
from reaching `main`.

## 2. Scope

### In scope

| Area | What we test | Backlog |
| --- | --- | --- |
| Validation rules | The 11 rules and their reject reason keys, including boundaries | #17, #24 |
| Trade API | Create, list (search, filter, paging), get, amend, cancel; the error format | #12, #13, #16, #25, #26 |
| Import | Reading CSV and JSON files, row validation, saving valid rows, rejected rows and the summary, upload and history | #14, #17, #19, #22 |
| Audit log | One entry per create, amend and cancel, with before and after values | #20 |
| Database | The migration on an empty database; the constraints that stop bad data | #8 |
| Screens | Trade list, trade form, import page, cancel action | #18, #23, #28, #29 |
| Data quality | Stored trades have no blanks, duplicates or impossible values | #27, #30 |
| Performance | The trade list under load; a 100,000-row import | #34 |
| Delivery | The CI quality gates themselves block a failing change | #10, #32 |

### Out of scope

| Not tested | Why |
| --- | --- |
| Login and roles (#44) | Not built in this project; backlog only |
| Scheduled import from a broker API (#45) | Backlog only |
| Analytics (#46) | Proposed stories, not accepted yet |
| Security testing (penetration, authentication attacks) | No login in the MVP; noted as a risk for later |
| Browsers other than Chrome, mobile layouts | The demo runs in Chrome on a laptop |
| Real market data and real money | TradeFlow is a training system with generated data |
| The sample data generator script | A tool, not part of the app; its output files are checked by the tests that use them |

## 3. Test levels

| Level | What it proves | Tool | Where it lives | Runs | Owner |
| --- | --- | --- | --- | --- | --- |
| **L1 Unit** | One rule or one function is right, including its edges | xUnit | `server/tests/TradeFlow.Tests` | Every PR | Whoever wrote the code |
| **L2 Component** | The file reader and the row validator work on whole files | xUnit + the files in `sample-data/` | `server/tests/TradeFlow.Tests` | Every PR | Tharushi |
| **L3 Integration** | Saving works on a real PostgreSQL: transactions, constraints, the migration | xUnit + PostgreSQL 16 | `server/tests/TradeFlow.Tests/Postgres` | Every PR | Tharushi, Deshani |
| **L4 API** | Every endpoint, happy path and error cases, from the outside | xUnit + WebApplicationFactory + PostgreSQL 16 | `server/tests/TradeFlow.Tests/Postgres` | Every PR | Zeenath, Deshani |
| **L5 End-to-end** | The four main journeys work in a real browser | Playwright | `tests/e2e` | Every PR | Zeenath |
| **L6 Non-functional** | Speed under load; stored data quality | k6; data quality checks | `tests/performance` | Merge to `main` | Zeenath, Tharushi |
| **Exploratory** | The problems nobody wrote a requirement for | Time-boxed sessions | Findings logged as bugs | Sprint 2 | Zeenath |

The database for L3 and L4 is a real PostgreSQL 16, never a mock: `docker compose up -d db`
on a laptop, a service container in CI. The test database (`tradeflow_test`) is rebuilt from
the migrations on every run.

## 4. Test design techniques

Named here; explained with examples in [`test-strategy.md` §3](test-strategy.md#3-the-techniques-and-what-each-one-is-for).

- **Equivalence partitioning** and **boundary value analysis** for every validation rule
- **Table-driven tests** (xUnit `[Theory]`): one row per rule, each asserting its reason key
- **State transition testing** for the trade status: `NEW → AMENDED → CANCELLED`, and the moves that are refused
- **Reconciliation**: accepted + rejected = rows read, for every import
- **Error guessing** and **exploratory testing** for what the criteria missed

## 5. Tools

| Purpose | Tool |
| --- | --- |
| Unit, component, integration and API tests | xUnit, WebApplicationFactory (.NET 10) |
| Coverage | coverlet; CI fails under 70% line coverage |
| Database for tests | PostgreSQL 16 (Docker locally, a service container in CI) |
| Browser tests | Playwright |
| Load tests | k6 |
| Data quality | C# SQL checks: the suite on the trades table (`GET /data-quality`, #27) and a report per import (#30). Decided instead of Great Expectations ([ADR-004](adr/004-backend-in-csharp.md)) |
| Code style and static checks | `dotnet format`, .NET analyzers (warnings are errors), ESLint |
| CI | GitHub Actions: the `backend` and `frontend` jobs must pass before a merge |
| Defects | GitHub Issues with the bug template and triage labels ([README §10](../README.md#10-defect-reporting)) |

## 6. Test environments

| Environment | Used for | How |
| --- | --- | --- |
| Laptop | Writing and running tests before a push | `docker compose up -d db`, then `dotnet test` in `server/` |
| CI (GitHub Actions) | Every pull request, the merge gate | `.github/workflows/lint-and-test.yml` |
| Full stack, local | Manual and E2E tests of the screens | `docker compose up --build -d`, website on port 3000 |
| Staging | The demo dry run and the performance tests | Deployed automatically on merge to `main` (#35) |

**Test data:** the files in `sample-data/` (20 and 1,000 valid trades, a 100,000-row file
generated locally, and `trades_invalid.csv` with one bad row per rule). Each test creates its
own data and starts from empty tables.

## 7. Entry and exit criteria

### A story

- **Entry:** its acceptance criteria are written and agreed with Chamal.
- **Exit:** merged behind green CI; every acceptance criterion has a passing test or a
  recorded manual check; the new behaviour has a test that fails without the change.

### Sprint 1

- **Entry:** the repository, board and CI exist.
- **Exit:** the stack runs from one `docker compose up`; the migration applies to an empty
  database; sample data exists; the core trade API and the import validation are tested;
  this plan, the acceptance criteria and the test cases are written; CI blocks a failing PR.

### Sprint 2 and the demo

- **Entry:** Sprint 1 exit met, or the gaps are on the board with an owner.
- **Exit:**
  - every Must acceptance criterion has a passing test;
  - unit, API, E2E and data quality tests run in CI;
  - coverage is at least 70%;
  - the k6 tests meet their thresholds;
  - no critical or major bug is open;
  - a full dry run passes on staging;
  - the test report (#41) is written.

### Suspending and resuming testing

Testing of a feature stops when a critical bug blocks most of its cases, or the test
environment is down. It resumes once the fix is merged and the environment is back, starting
with the cases that were blocked.

## 8. Roles

| Person | Responsibility in testing |
| --- | --- |
| Zeenath (QA) | This plan, test cases, API and E2E suites, performance tests, bug triage, test report |
| Tharushi (Data) | Rule, file and import tests; data quality checks; the CI gates |
| Deshani (SE) | Tests for the endpoints and screens she builds |
| Every developer | A failing test before the fix; tests pass locally before a push |
| Jude (PM) | Holds the gates: nothing merges red, nothing demos with a critical bug |
| Chamal (PO) | Writes and agrees the acceptance criteria the tests trace to |

## 9. Deliverables

| Deliverable | Where | Backlog |
| --- | --- | --- |
| Test plan (this document) | `docs/test-plan.md` | #5 |
| Test strategy | `docs/test-strategy.md` | #5 |
| Acceptance criteria | `docs/acceptance-criteria.md` | #6 |
| Test cases and traceability | `docs/test-cases.md` | #15 |
| Automated test suites | `server/tests/`, `tests/e2e/`, `tests/performance/` | #24–#26, #33, #34 |
| Bug reports | GitHub Issues | #11, #38 |
| Test summary report | `docs/test-report.md` | #41 |

## 10. Risks

| Risk | Mitigation |
| --- | --- |
| Tests are written after the code, so bugs are found late | Cases come from the acceptance criteria and are written in parallel with the build |
| Coverage is hit without real checks | Review tests in PRs; mutation testing on the rules if time allows |
| E2E tests become flaky and get ignored | No fixed waits, independent data, flaky tests fixed rather than retried |
| Features land late (TMS-13, 20, 22), so their tests land late | Draft cases already exist in `test-cases.md`; tests are written with the feature |
| Data quality checks only run when someone asks | They run in the tests on every PR, and every import stores its own report (#30) |

The longer list, with the impact of each risk, is in
[`test-strategy.md` §7](test-strategy.md#7-risks-in-the-test-plan).
