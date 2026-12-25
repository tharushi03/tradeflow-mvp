# Test strategy

How we prove TradeFlow works: the levels and techniques in detail. The one-page plan (scope,
tools, environments, entry and exit criteria) is [`test-plan.md`](test-plan.md); this document
is the detail behind it. Companion to [`role-views.md`](role-views.md), which shows the
architecture this plan is layered on top of.

| | |
| --- | --- |
| **Owner** | Zeenath (QA Engineer) |
| **Contributors** | Tharushi (pipeline suites), Deshani (API and UI suites) |
| **Product owner** | Chamal — supplies the acceptance criteria this traces to |
| **Backlog** | #5 (test plan), #6 (acceptance criteria), #15 (test cases), #24–#26, #33, #34 |

---

## 1. The plan in one page

**We test in the order that finds bugs cheapest.** A bug found in a unit test costs
minutes to fix. The same bug found during the demo costs the team a slot in the sprint.

```mermaid
flowchart TB
    L5["L5 · E2E<br/><b>Playwright</b><br/>~4 critical journeys<br/>minutes"]
    L4["L4 · API<br/><b>xUnit + WebApplicationFactory</b><br/>every endpoint, happy + error<br/>seconds"]
    L3["L3 · Integration<br/><b>real PostgreSQL 16</b><br/>transactions, idempotency<br/>seconds"]
    L2["L2 · Component<br/><b>loader · normaliser · splitter</b><br/>golden files, invariants<br/>milliseconds"]
    L1["L1 · Unit<br/><b>rules · services · state machine</b><br/>milliseconds"]

    L5 --> L4 --> L3 --> L2 --> L1

    classDef qa fill:#f3e8ff,stroke:#7e22ce,color:#581c87
    class L1,L2,L3,L4,L5 qa
```

**Three rules we do not bend**

1. **A rule lives in one place, and it is tested in one place.** If a rule is in
   `TradeFlow.Core`, the unit test for it is L1 and it runs on every PR. No exceptions for "it is
   only used by the pipeline".
2. **Every endpoint needs a happy-path test and an error-case test.** An endpoint with
   only a happy path is not tested, it is demonstrated.
3. **Coverage is a floor, not a target.** 70% is the minimum. A suite that hits 70% by
   asserting `is not None` everywhere passes the gate and catches nothing. That is what
   mutation testing is for.

---

## 2. The levels, in detail

### L1 — Unit tests

**Owner:** whoever wrote the code. **Runs:** every PR, in seconds. **Gate:** all pass,
coverage ≥ 70%.

| What | Technique | Example that earns its place |
| --- | --- | --- |
| One validation rule | **Equivalence partitioning** + **boundary value analysis** | `quantity`: reject `-1`, `0`; accept `1`, `0.01`. Reject `1_000_000` only if a max exists — do not invent a limit |
| All validation rules together | **Table-driven** (xUnit `[Theory]`) over the ten rules | One test case per rule, each asserting its own reason key |
| Trade state machine | **State transition testing** | `NEW → AMENDED` legal; `CANCELLED → AMENDED` refused; `NEW → CANCELLED` legal |
| Date rules | **Boundary value analysis** around "today" | `trade_date == today` accepted; `trade_date == tomorrow` rejected; `settlement_date == trade_date` accepted |
| Reject reasons | **Closure test** over the enum | Every `RejectReason` member is produced by at least one rule |
| Audit log writes | **Interaction test** with a fake repository | Amending a trade writes exactly one `audit_log` row with who, what and when |

**What must not live here.** Anything that needs a database, a browser or the filesystem
beyond a fixture file. If a unit test needs Postgres, it is an L3 test.

### L2 — Component tests

**Owner:** Tharushi. **Runs:** every PR.

| Component | Technique | What it catches |
| --- | --- | --- |
| CSV loader | **Golden file** — known-answer against `trades_valid_20.csv` | Wrong column order, wrong delimiter, a dropped trailing row |
| JSON loader | **Golden file** — the same data in JSON must give the same result | The two formats behaving differently |
| Normaliser | **Property-based** (FsCheck) over type coercion | `"500"` becoming `500.0`; `""` becoming `None`; a missing column becoming a silent `NaN` |
| Splitter | **Reconciliation invariant** — `accepted + rejected == rows read`, always | A row dropped between read and split |
| Splitter | **Metamorphic** — permuting the file's row order must not change the counts or the per-row verdicts | Order-dependent logic hiding in the splitter |
| Splitter | **Metamorphic** — the same file imported twice gives the same accepted set | The splitter depending on what is already in the database |
| Rejected rows | **Property-based** — every rejected row has exactly one reason and violates at least one rule | A row rejected for the wrong reason |
| Empty and degenerate input | **Equivalence classes** — empty file, header only, one column, one enormous cell | Crashes on the edges |

### L3 — Integration tests

**Owner:** Tharushi (write path) and Deshani (repositories). **Runs:** every PR. **Tool:**
a real PostgreSQL 16 in Docker (`docker compose up -d db` locally, a service container in
CI), not a mock and not SQLite. The test database is rebuilt from the migrations on every run.

| Scenario | Technique | What it catches |
| --- | --- | --- |
| Repository read and write | **Integration** against real Postgres | SQL that works on SQLite and fails on Postgres — `NUMERIC` precision, `JSONB`, timezone handling |
| EF Core migration | **Migration test** on an empty database | A migration that only works against a populated one |
| Import transaction | **Integration** — a failing write must leave no partial rows | A half-written import surviving a rollback |
| Idempotency | **Repeat test** — the same file twice must not double-insert | A duplicate `trade_id` slipping into the database |
| Rejected row persistence | **Integration** — the reason key is stored, not a message | Free-text reasons sneaking back in |
| Audit log | **Integration** — the row is written inside the same transaction | An audit row surviving a rolled-back trade |

> **Why a real PostgreSQL and not SQLite:** the validation rules compare dates and decimals.
> SQLite's type affinity and lack of true `NUMERIC` will happily accept values Postgres
> rejects, so a suite that passes on SQLite can still ship a broken migration. The
> container costs a few seconds per run and buys the truth.

### L4 — API tests

**Owner:** Zeenath. **Runs:** every PR. **Tool:** xUnit + WebApplicationFactory, against the app with the
container database.

Every endpoint gets both cases. The error cases are the ones that earn their keep.

| Endpoint | Happy path | Error cases that must exist |
| --- | --- | --- |
| `POST /trades` | A valid trade returns `201` with the stored trade | Missing `price`; `price = 0`; `side = "MAYBE"`; duplicate `trade_id`; `settlement_date` before `trade_date`; future `trade_date`. All return `422` **with field-level detail** |
| `GET /trades` | Returns a page | Filters by date, instrument, side, status; an unknown filter returns `422`, not an empty page; pagination past the end returns an empty page, not an error |
| `GET /trades/{id}` | Returns the trade | Unknown ID returns `404` |
| `PUT /trades/{id}` | Amends and writes an audit row | Amending a cancelled trade returns `409`; unknown ID returns `404` |
| `POST /trades/{id}/cancel` | Sets `CANCELLED` | Cancelling twice is harmless (still `200`, nothing changes); unknown ID returns `404`; nothing is ever hard-deleted |
| `POST /imports` | Accepts a valid file, returns accepted and rejected counts | An empty file, a file with unknown headers and a malformed file each return a clear error, not a `500` |
| `GET /imports` | Lists import runs | — |
| `GET /health` | Returns `200` | — |

**Two techniques layered on top of the table**

- **OpenAPI response validation** — every response body is validated against the published
  schema. This catches a field renamed in the code but not in the contract, which no
  hand-written assertion would necessarily notice.
- **Contract test against the import page** — the import page reads
  `summary.accepted` and `summary.rejected`. A test asserts the API returns exactly those
  keys. This is what stops the API and the UI from drifting apart, and it is the test that
  would have caught the seam problem described in
  [ADR-002](adr/002-shared-validation-rules.md).

### L5 — End-to-end tests

**Owner:** Zeenath. **Runs:** every PR. **Tool:** Playwright.

**Only four journeys.** E2E is the slowest and the flakiest level, so it carries the
journeys that would be embarrassing to break and nothing else.

| Journey | Asserts |
| --- | --- |
| Create a trade | The form validates, the trade appears in the list, the list survives a page reload |
| Amend a trade | The change is visible in the list and the quantity is correct |
| Cancel a trade | The confirm step appears, the status changes to `CANCELLED`, the trade is **still in the list** |
| Import a file | The counts match the file, and a known-bad row appears in the rejected list **with its reason** |

**Rules**

- No `waitForTimeout`. Wait for a specific condition, or the test is flaky.
- Each test creates its own data and does not depend on another test's data.
- On failure, the trace and screenshot are saved as CI artefacts.
- The E2E suite runs against a seeded database, not against whatever the previous test left
  behind.

### L6 — Non-functional tests

**Owner:** Zeenath, with Tharushi. **Runs:** merge to `main`, and nightly.

| Check | Tool | Threshold | Notes |
| --- | --- | --- | --- |
| Trade list under load | k6 | p95 under the agreed threshold | 50 virtual users, paging and filtering |
| 100k-row import | k6 | Completes inside the agreed time | The real test of the pipeline |
| Soak | k6 | No memory growth over repeated imports | Catches a connection or file-handle leak |
| API error rate | k6 | No `5xx` under normal load | Any `5xx` under load is a bug, not a statistic |
| Data quality on the trades table | C# SQL checks (`DataQualitySuite`, `GET /data-quality`) | All checks pass | The suite runs in the tests on every PR; each import keeps its own report (#30) |

---

## 3. The techniques, and what each one is for

A **level** says where a test runs. A **technique** says how it probes. These are the
techniques we are actually using, and the specific failure each one is chosen for.

| Technique | Level | The failure it is chosen for |
| --- | --- | --- |
| **Equivalence partitioning** | L1, L2, L4 | Ten rules tested with one case each instead of one case per possible value |
| **Boundary value analysis** | L1, L4 | `settlement_date == trade_date`, `quantity == 1`, `price == 0.01`, `trade_date == today` — the values where off-by-one errors live |
| **State transition testing** | L1, L4, L5 | The legal and illegal paths through `NEW → AMENDED → CANCELLED` |
| **Table-driven tests** | L1, L4 | Ten rules as ten rows of one parametrised test, so adding a rule is adding a row |
| **Golden file / known-answer** | L2 | The loader produces exactly the expected rows from a fixed input |
| **Property-based testing** | L1, L2 | Generated inputs find the case nobody thought of. Coercion and the reason-per-rejected-row invariant are where this pays |
| **Metamorphic testing** | L2, L3 | Row order must not matter; the same file twice must give the same answer. Catches bugs no example-based test would |
| **Reconciliation invariants** | L2, L3 | `accepted + rejected == rows read`. A constant that must hold after every operation |
| **OpenAPI response validation** | L4 | The response matches the published contract, not just what the test expected |
| **Consumer contract tests** | L4, L5 | The UI's expectations of the API are asserted, so the two cannot drift |
| **Mutation testing** | L1, L2 | The tests are actually testing. A mutated validator that no test catches is a coverage lie |
| **Negative and malformed input** | L1, L2, L4 | Empty file, header-only file, wrong headers, embedded newline, wrong encoding, a BOM, one enormous cell, a file that is not really CSV |
| **Exploratory testing** | L5 | The requirement nobody wrote down. Time-boxed, chartered, and its findings become cases |
| **Concurrency testing** | L3 | Two imports at once; an amend racing a cancel |
| **Idempotency testing** | L3 | The same file twice must not double-insert |

### Why mutation testing is on the list

Coverage measures which lines ran. It does not measure whether the assertions would notice
a change. A validator with three assertions can reach 100% line coverage while checking
almost nothing.

Mutation testing changes the code on purpose — flip `>` to `>=`, delete a rejection — and
checks whether a test fails. If no test fails, the mutation survives, and the code was not
really covered.

We run it on `TradeRules.cs` and the service layer, not on everything. A surviving
mutation in the validator is the most expensive kind of bug we can ship, because it means
invalid trades get stored and nobody notices until the data quality suite catches it
months later.

---

## 4. Traceability

Every acceptance criterion from Chamal must map to at least one test. If it does not, it
is not verified, and we say so rather than pretending.

| # | Acceptance criterion | Level | Test | Issue |
| --- | --- | --- | --- | --- |
| AC-01 | A valid trade can be created and appears in the list | L1, L4, L5 | `test_trades_create`, `create-trade.spec.ts` | #12, #18, #33 |
| AC-02 | An invalid field returns `422` with field-level errors | L1, L4 | `test_trades_create_invalid` | #12, #26 |
| AC-03 | Trades can be filtered by date, instrument, side and status | L4 | `test_trades_filters` | #13, #26 |
| AC-04 | Trades paginate | L4 | `test_trades_pagination` | #13, #26 |
| AC-05 | A cancelled trade is marked `CANCELLED` and never deleted | L1, L4, L5 | `test_trades_cancel`, `cancel-trade.spec.ts` | #16, #29, #33 |
| AC-06 | Every create, amend and cancel writes an audit row | L1, L3 | `test_audit_log` | #20 |
| AC-07 | A CSV file loads and its valid rows are stored | L2, L4 | `test_loaders_csv`, `test_imports_csv` | #14, #26 |
| AC-08 | A JSON file loads and gives the same result as the CSV | L2 | `test_loaders_json` | #14, #24 |
| AC-09 | Every validation rule rejects with its own reason key | L1, L2 | `test_rules`, `test_reject_reasons` | #17, #24 |
| AC-10 | A file with a broken row gives a clear error, not a crash | L2, L4 | `test_loaders_malformed` | #14, #26 |
| AC-11 | The import summary shows accepted and rejected counts | L2, L3, L5 | `test_import_summary`, `import.spec.ts` | #19, #33 |
| AC-12 | Each rejected row shows its reason | L2, L5 | `test_rejected_rows`, `import.spec.ts` | #19, #28, #33 |
| AC-13 | The stored data has no nulls, duplicates or out-of-range values | L3, L6 | Data quality suite and per-import report | #27, #30 |
| AC-14 | A 100k-row import completes within the agreed time | L6 | `import-100k.js` | #34 |
| AC-15 | A failing check blocks the merge | CI | The CI workflow itself | #10, #32 |

**Coverage of the matrix.** Every Must story has at least one row. The traceability matrix
is regenerated as part of the test report (#41), so a gap is visible rather than assumed
away.

---

## 5. Entry and exit criteria

### Per story

**Entry** — the acceptance criteria exist and are agreed with Chamal; for anything touching
`TradeFlow.Core`, the contract is published.

**Exit** — the code is merged behind green CI; every acceptance criterion for that story
has a passing test; the new behaviour has a test that fails without the change; the
documentation is updated.

### Per sprint

**Sprint 1 exit (6 December)**

- [ ] The stack runs from one `docker compose up`
- [ ] The schema and first migration apply cleanly to an empty database
- [ ] Sample data exists at 20, 1k and 100k rows, plus a file of known-bad rows
- [ ] `POST /trades` and `GET /trades` work and are tested
- [ ] The pipeline parses, validates and splits, with the reason keys
- [ ] The test plan and the acceptance criteria are written and traced
- [ ] CI runs lint and unit tests and blocks a failing PR

**Sprint 2 exit (12 December)**

- [ ] Every Must acceptance criterion in the matrix has a passing test
- [ ] The full suite — unit, API, E2E, data quality — runs in CI
- [ ] The coverage gate is at 70% or better
- [ ] The k6 import test meets its threshold
- [ ] The staging deployment is automatic and working
- [ ] The Grafana dashboard shows the four metrics
- [ ] No critical or major defect is open

**Demo gate (13 December)**

- [ ] A full dry run passes end to end, on staging, with seeded data
- [ ] The test report exists
- [ ] The demo script is rehearsed

---

## 6. Where each side's work sits

| Owner | Suites | Issues |
| --- | --- | --- |
| **Tharushi** — Data | L2 in full, L1 for the rules, L3 for the write path, the data quality suite, the k6 import script | #9, #14, #17, #19, #24, #27, #30, #34 |
| **Deshani** — SE | L1 for the services and the state machine, L3 for the repositories, L4 for the endpoints she owns, L5 for the UI journeys | #12, #13, #16, #20, #25, #26, #33 |
| **Zeenath** — QA | The plan, the acceptance criteria, the traceability matrix, L4 for every endpoint, the E2E suite, the k6 list test, the test report | #5, #6, #15, #26, #33, #34, #41 |
| **Jude** — PM | The gates, the board, the risk register | — |
| **Chamal** — Product Owner | The acceptance criteria these tests trace to | #6 |

### The schedule that makes this possible

Zeenath does not start testing on 7 December when the code is ready. She writes the test
cases and the L1 and L2 suites during Sprint 1, against the published contracts, and then
runs L4 and L5 against the real API. The dependency chain in
[`role-views.md`](role-views.md#6-the-dependency-chain-in-order) shows how the hand-off
works.

---

## 7. Risks in the test plan

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Tests written after the code | Bugs found late, no time to fix | Cases drafted in Sprint 1 from acceptance criteria, in parallel with the build |
| The suite passes but proves little | False confidence, demo surprises | Mutation testing on the rules and services |
| E2E becomes flaky | The gate stops being trusted, so people ignore it | No fixed timeouts, independent test data, quarantined flakes fixed rather than retried |
| The pipeline is tested only through the API | Root causes are slow to find | L2 in full, so a bad row is diagnosed without the API in the way |
| Coverage gate becomes a target | Tests written to hit lines | Mutation score reported alongside, and reviewed at the Sprint 2 review |
| Integration tests are slow, so they get skipped | The layer that catches SQL and transaction bugs goes dark | They run in CI on every PR against a PostgreSQL service container, and `REQUIRE_TEST_DB=1` fails the job instead of skipping them |

---

## Related documents

- [`test-plan.md`](test-plan.md) — the one-page plan: scope, tools, environments, entry and exit criteria
- [`test-cases.md`](test-cases.md) — the test cases, traced to the acceptance criteria
- [`role-views.md`](role-views.md) — the four role perspectives and the seam contract
- [`adr/`](adr/) — the three decisions this plan depends on
- [`../README.md`](../README.md#9-testing-and-quality) — the quality gates summary
