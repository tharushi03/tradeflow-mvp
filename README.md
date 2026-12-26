# TradeFlow

A web application for recording, viewing and managing trade transactions. It imports trade
data from external sources, validates every row, and stores what is valid in a database.
Automated tests, data quality checks and a CI/CD pipeline stop defective changes from
reaching `main`.

> **Status: Sprint 1 — repository skeleton in place, application under construction.**
> Demo target: 13 December 2026. See [section 13](#13-where-we-are) for what is done.

---

## Table of contents

1. [What TradeFlow does](#1-what-tradeflow-does)
2. [Objectives](#2-objectives)
3. [Scope](#3-scope)
4. [Trade data model](#4-trade-data-model)
5. [Architecture](#5-architecture)
6. [Tech stack](#6-tech-stack)
7. [Repository structure](#7-repository-structure)
8. [Getting started](#8-getting-started)
9. [Testing and quality](#9-testing-and-quality)
10. [Defect reporting](#10-defect-reporting)
11. [Glossary](#11-glossary)
12. [Team](#12-team)
13. [Where we are](#13-where-we-are)
14. [Contributing](#14-contributing)
---

## 1. What TradeFlow does

Trading teams need trade records they can trust. TradeFlow gives users one place to:

- **Record** trades manually through a web form
- **View, search and filter** trades
- **Edit or cancel** trades, with every change in the audit log
- **Import** trade files (CSV/JSON) from external sources
- **Validate** each imported row and get a report of rejected rows with the reason for each one

Think of it like a bank's record book, but digital and careful. People can write in trades one
by one, or bring in a whole file of trades at once. Before anything is saved, the system
checks every row: good rows are kept, bad rows are rejected with a clear reason.

**Trade data is not live market data.** Prices jumping up and down on a screen are market
data, and we do not touch that. Trade data records a deal that already happened, so we never
need real-time feeds.

Quality is a core feature of the project, not something added at the end. The repository
includes automated tests, data quality checks, performance tests, monitoring and a
defect-reporting workflow. A working app with no tests would be only half done.

## 2. Objectives

1. **Manage trades reliably**: full create, read, update and cancel lifecycle for trade records.
2. **Ingest external data safely**: validate every imported row, store valid rows and report rejected ones.
3. **Demonstrate quality**: automated tests, data quality checks, performance tests, monitoring and defect tracking.
4. **Ship safely**: a CI/CD pipeline whose quality gates block failing changes from reaching `main` or staging.

## 3. Scope

### In scope (MVP)

| Feature | Notes |
| --- | --- |
| Trade CRUD | Cancel is a status change. Trades are never hard-deleted |
| Trade list | Search, filter (date, instrument, side, status), pagination |
| File import | CSV and JSON upload |
| Row validation and rejection report | Rules listed in [server/README.md](server/README.md#validation-rules) |
| Trade audit log | Records who performed CREATE, AMEND and CANCEL operations, when they occurred, and the before/after values |
| Import history | Who imported what, when, and the result |
| Data quality checks | Nulls, duplicates, value ranges, freshness |
| Automated tests | Unit, API and UI end-to-end tests |
| CI/CD with quality gates | Merge and deploy are blocked when a gate fails |
| Performance tests | Import and trade-list endpoints |
| Monitoring | Request rate, errors, latency, import statistics |
| Defect reporting | GitHub Issues bug template, labels and triage |

### Stretch goals

- Scheduled import from a mock broker API (#45)
- Login with roles (trader / viewer) (#44)

### Out of scope

- Real market data, P&L calculation, settlement and multi-tenancy

## 4. Trade data model

| Field | Type | Validation rule |
| --- | --- | --- |
| `trade_id` | string | Required and unique. Duplicates are rejected |
| `trade_date` | date | Required. Cannot be in the future |
| `settlement_date` | date | On or after `trade_date` |
| `instrument` | string | Required (ticker or ISIN) |
| `side` | enum | `BUY` or `SELL` |
| `quantity` | decimal | Greater than 0 |
| `price` | decimal | Greater than 0 |
| `currency` | string | 3-letter ISO 4217 code |
| `counterparty` | string | Required |
| `trader` | string | Required |
| `status` | enum | `NEW`, `AMENDED`, `CANCELLED` |

Example row — on 20 November a trader called Nimal bought 500 John Keells shares at
Rs. 195.50 each from ABC Securities:

| Field | Value |
| --- | --- |
| `trade_id` | `T1001` |
| `trade_date` | `2026-11-20` |
| `settlement_date` | `2026-11-24` |
| `instrument` | `JKH.N0000` |
| `side` | `BUY` |
| `quantity` | `500` |
| `price` | `195.50` |
| `currency` | `LKR` |
| `counterparty` | `ABC Securities` |
| `trader` | `Nimal` |
| `status` | `NEW` |

## 5. Architecture

```
 ┌──────────────┐   REST    ┌───────────────────┐         ┌──────────────────┐
 │  Next.js UI  │ ────────▶ │ ASP.NET trade API │ ──────▶ │    PostgreSQL    │
 └──────────────┘           └─────────┬─────────┘         │  trades          │
                                      │ upload            │  import_runs     │
 ┌──────────────┐           ┌─────────▼─────────┐         │  rejected_rows   │
 │ Trade files  │ ────────▶ │  Import pipeline  │ ──────▶ │  audit_log       │
 │ (CSV / JSON) │           │ validation + DQ   │         └──────────────────┘
 └──────────────┘           └─────────┬─────────┘
                                      │ metrics
                          ┌───────────▼────────────┐
                          │ Prometheus + Grafana   │
                          └────────────────────────┘

 CI/CD (GitHub Actions, every PR):
 lint + unit tests → API + data checks → E2E (Playwright) → load test (k6) → deploy to staging
 A failed step blocks the merge and the deploy.
```

### The parts

| Part | What it does | Tool |
| --- | --- | --- |
| Frontend (UI) | The screens users click on: trade list, form, import page | Next.js |
| Backend (API) | Takes requests from the screens, applies the rules, talks to the database | ASP.NET Core (C#, .NET 10) |
| Import pipeline | Reads uploaded files, checks every row, splits good from bad | C# library inside the API (`TradeFlow.Core`) |
| Database | Keeps trades, import history, rejected rows and the change log | PostgreSQL |
| Data quality checks | Checks the stored data stays clean: no blanks, duplicates or impossible values | C# SQL checks |
| Containers | Packs each part so it runs the same on every laptop | Docker, Docker Compose |
| CI/CD pipeline | Runs all checks on every code change and only ships what passes | GitHub Actions |
| Monitoring | Live dashboard: how busy the app is, errors, speed, import results | Prometheus, Grafana |

You do not need to master every tool. Each person goes deep on the parts they own and only
needs the basic idea of the rest.

## 6. Tech stack

| Layer | Technology |
| --- | --- |
| Frontend | Next.js, TypeScript |
| Backend API | C#, .NET 10, ASP.NET Core minimal APIs |
| Import and validation | C# (`TradeFlow.Core`), shared by the API and the import |
| Data quality | C# SQL checks: a suite on the trades table, a report per import |
| Database | PostgreSQL, EF Core migrations |
| Unit and API tests | xUnit, WebApplicationFactory, coverlet |
| UI E2E tests | Playwright |
| Performance tests | k6 |
| Containers | Docker, Docker Compose |
| CI/CD | GitHub Actions |
| Code quality | dotnet format, .NET analyzers (warnings are errors), ESLint, SonarCloud |
| Monitoring | Prometheus, Grafana |
| Project and defect tracking | GitHub Projects, GitHub Issues |

## 7. Repository structure

```
tradeflow-mvp/
├── server/             # C# backend, .NET 10 — see server/README.md
│   ├── src/
│   │   ├── TradeFlow.Api/    # ASP.NET Core trade API         → #12 #13 #16 #20 #22
│   │   ├── TradeFlow.Core/   # rules, reject reasons, file reader, import validation
│   │   │                     # — one source of truth          → #14 #17 #19
│   │   └── TradeFlow.Data/   # EF Core entities and migrations → #8
│   └── tests/
│       └── TradeFlow.Tests/  # xUnit unit + API tests         → #24 #25 #26
├── pipeline/
│   └── sample_data/    # sample-data generator (Python script) → #9
├── frontend/           # Next.js UI                           → #18 #23 #28 #29
├── tests/
│   ├── e2e/            # Playwright, the real website        → #33
│   └── performance/    # k6, many users at once              → #34
├── monitoring/         # Prometheus + Grafana config         → #31 #36
├── sample-data/        # valid and invalid trade files       → #9
├── docs/               # architecture, test plan, decisions   → #5 #15 #41 #46
│   ├── role-views.md   # the architecture from four role perspectives
│   ├── test-strategy.md# the test plan: levels, techniques, traceability
│   └── adr/            # architecture decision records
├── backlog/            # backlog CSV and the GitHub importer
├── .github/
│   ├── ISSUE_TEMPLATE/ # bug and feature templates
│   ├── workflows/      # CI/CD                               → #10 #32 #35 #37
│   └── PULL_REQUEST_TEMPLATE.md
├── .editorconfig
├── .env.example        # copy to .env — never commit .env
├── .gitignore
├── CONTRIBUTING.md     # branch naming, commit format, DoD
├── LICENSE
└── README.md
```

Every folder carries a short `README.md` explaining what belongs in it, who owns it and
which backlog issue fills it. Start there before you add code.

## 8. Getting started

### Prerequisites

| Tool | Version | Needed for |
| --- | --- | --- |
| Git | 2.30+ | Everything |
| Docker Desktop | 4.x | Postgres and the local stack |
| .NET SDK | 10 | Backend and its tests |
| Python | 3.11+ | Only to regenerate the sample data |
| Node.js | 20+ | Frontend, Playwright |
| k6 | 0.50+ | Performance tests |

### Clone and configure

```bash
git clone https://github.com/tharushi03/tradeflow-mvp.git
cd tradeflow-mvp
cp .env.example .env
```

`.env` holds the local database credentials and service ports. It is git-ignored — never
commit it.

### Run the stack

```bash
docker compose up --build -d
```

| Service | URL |
| --- | --- |
| UI | http://localhost:3000 |
| API health check | http://localhost:8000/health |
| Grafana | http://localhost:3001 |

### Run a service on its own

```bash
# Database
docker compose up -d db

# API
cd server && dotnet run --project src/TradeFlow.Api     # http://localhost:8000

# Frontend
cd frontend && npm install && npm run dev
```

### Run the tests

```bash
cd server && dotnet test                                 # unit + API (API tests need the db running)
cd frontend && npx playwright test ../tests/e2e          # end to end
k6 run tests/performance/list-trades.js                  # performance
```

## 9. Testing and quality

| Check | Tool | Runs | Gate | Owner |
| --- | --- | --- | --- | --- |
| Lint and format | dotnet format, .NET analyzers, ESLint | Every PR | No errors, no warnings | Whoever wrote the code |
| Unit tests + coverage | xUnit + coverlet | Every PR | All pass, line coverage ≥ 70% | Whoever wrote the code |
| API tests | xUnit + WebApplicationFactory, against real PostgreSQL | Every PR | All pass | Zeenath |
| Data quality | C# SQL checks | Every PR (tests) + every import (report) | All checks pass | Tharushi |
| UI E2E | Playwright | Every PR | All pass | Zeenath |
| Performance | k6 | Merge to `main` | p95 latency under the threshold | Zeenath |

The golden rule: a bug found by a robot before we merge is cheap. A bug found during the
demo is expensive.

Each quality practice produces proof an examiner can see:

| Practice | Proof we show | Owner |
| --- | --- | --- |
| Unit tests | Green test run + coverage % | Whoever wrote the code |
| API tests | Test report in CI | Zeenath |
| E2E tests | Playwright report and screenshots | Zeenath |
| Data quality checks | Data quality report per import | Tharushi |
| Performance tests | k6 report: speed and error rate | Zeenath |
| CI/CD quality gates | Red/green checks on every pull request | Tharushi |
| Monitoring | Grafana dashboard | Tharushi |
| Defect reporting | Bug list on GitHub with history | Zeenath |


## 10. Defect reporting

Defects are reported on GitHub Issues using the [bug template](.github/ISSUE_TEMPLATE/bug.md).
Every bug needs the steps to reproduce, the expected result, the actual result,
the severity and the environment.

### Label convention

Backlog priorities and defect severity are maintained separately, as agreed in #49.

**Backlog labels**

| Label | Meaning |
| --- | --- |
| `priority:must` | Essential project requirement |
| `priority:should` | Important project requirement |
| `priority:could` | Optional project requirement |

**Defect labels**

| Label | Meaning |
| --- | --- |
| `bug` | Something is not working as expected |
| `severity:critical` | The app is unusable, data is lost or corrupted, or security is affected |
| `severity:major` | A core feature is broken with no workaround |
| `severity:minor` | A defect with a workaround, or a cosmetic problem |
| `status:needs-triage` | Newly reported defect awaiting review |
| `duplicate` | Same as another issue, which is linked |
| `invalid` | Report confirmed not to be a valid defect, with the reason recorded |

The `priority:` prefix is reserved for backlog tasks. Defects are classified
using severity labels. Critical defects are addressed first, followed by major
and minor defects.

### Triage process

1. **Report** — the tester creates a GitHub issue using the bug template,
   provides reproduction steps and proposes a severity.
2. **Triage** — the designated triage reviewer reviews new defects every
   working day, reproduces the issue, confirms the severity label and removes
   `status:needs-triage`. Duplicate reports are linked to the original issue.
   Invalid reports are closed with a documented reason. Reports that cannot
   yet be reproduced remain open pending further evidence.
3. **Assign** — the reviewer assigns the defect to the responsible developer.
4. **Fix** — the developer investigates the root cause, implements the fix,
   adds a regression test where applicable and creates a pull request.
   The pull request references the defect issue.
5. **Re-test** — a reviewer other than the developer who implemented the fix
   verifies the original reproduction steps and checks for regressions.
   If verification fails, the defect returns to the developer.
6. **Close** — the defect is closed only after the fix is merged and
   independent re-testing has passed. Verification evidence is recorded
   in the GitHub issue.
7. **Report** — the test summary in `docs/test-report.md` (#41) records
   defects and their final status.

### Defect management rules

- Every confirmed defect must have the `bug` label and one severity label.
- Backlog priority labels must not be used to classify defect urgency.
- Critical defects must be communicated to the team on the day they are reported.
- Critical defects are fixed before major and minor defects.
- No demo or release is permitted while a critical or major defect remains open.
- A developer must not be the sole reviewer of their own defect fix.
- Defects must not be closed before independent re-testing.
- Use a non-closing issue reference in pull requests when verification
  is required after merging.

### Defect workflow

```mermaid
flowchart LR
    R["Report defect"] --> T{"Triage"}
    T -->|More evidence needed| E["Request evidence"]
    E --> T
    T -->|Invalid| I["Close: invalid"]
    T -->|Duplicate| D["Close: duplicate"]
    T -->|Confirmed| A["Confirm severity and assign"]
    A --> F["Fix and regression test"]
    F --> P["Pull request and CI"]
    P --> Q{"Independent re-test"}
    Q -->|Failed| F
    Q -->|Passed| S["Record verification evidence"]
    S --> C["Merge if pending and close"]
```


## 11. Glossary

| Word | Plain meaning |
| --- | --- |
| API | The "door" the frontend uses to ask the backend for things, e.g. "give me all trades" |
| Endpoint | One specific door of the API, e.g. `POST /trades` (add a trade) |
| CRUD | Create, Read, Update, Delete — the four basic things you do with records |
| CSV / JSON | Two common file formats for data. CSV looks like a spreadsheet; JSON looks like `{"price": 195.5}` |
| Validation | Checking a value follows the rules before saving it |
| Data quality | How clean and trustworthy the stored data is overall |
| Pipeline (data) | A chain of steps data goes through: read → check → save |
| Pipeline (CI/CD) | A chain of automatic checks code goes through before going live |
| CI | Continuous Integration: every change is automatically built and tested |
| CD | Continuous Deployment: changes that pass are automatically put online |
| Quality gate | A check that must pass, or the change is blocked |
| Repo (repository) | The project's folder on GitHub, with full history |
| Branch | Your own copy of the code to work on without touching the main version |
| Pull request (PR) | A request to add your branch's changes to `main`, where others review them |
| Merge | Joining approved changes into `main` |
| Docker container | A sealed box that runs one part of the app the same way everywhere |
| Staging | A practice copy of the live website, used for testing and for the demo |
| Coverage | The percentage of our code that tests actually run |
| p95 latency | 95% of requests are faster than this time. A common speed measure |
| Defect / bug | Something that does not work as expected |
| Severity | How bad a bug is: critical, major or minor |
| Priority | Importance of a backlog task: must, should or could |
| Acceptance criteria | The exact conditions a feature must meet to count as done |
| Sprint | A fixed block of work time. One week for us |
| Backlog | The full list of work still to do |

## 12. Team

| Member | Role | You build | You help with |
| --- | --- | --- | --- |
| Tharushi | SE / Data / DevOps | Import pipeline, validation rules, database, data quality checks, Docker, CI/CD, monitoring | Backend, test automation in CI |
| Deshani | Software Engineer | Trade API, business rules, all UI screens, unit tests for her code | API design, test-friendly UI |
| Zeenath | QA Engineer | Test plan, test cases, API tests, E2E tests, performance tests, bug process, test report | Acceptance criteria and data quality rules |
| Jude | Project Manager | Delivery sequence, board, quality gates, risk register, demo | Keeps the dependency chain honest |
| Chamal | Product Owner | Acceptance criteria, priority order, scope | Decides what "done" means |

Nobody works alone, and every pull request is reviewed by someone else.

**How the work flows.** The direction of the arrows never changes, whatever the sprint:

```
Product Owner  ──acceptance criteria──▶  Data / DevOps
                                        (rules, schemas, reasons)
                                                │
                                                ▼
                                          SE  (API, UI)
                                                │
                                                ▼
                                          QA  (levels, techniques, suites)
                                                │
                                                ▼
                                          PM  (gates, board, demo)
```

Data defines the contracts, SE builds against them, QA verifies both, PM holds the line on
the gates. See [`docs/role-views.md`](docs/role-views.md) for the same picture drawn from
each role's side, and [`docs/test-strategy.md`](docs/test-strategy.md) for the test plan.


## 13. Where we are

Two sprints of one week each. The full task list with owners and due dates is in the
[backlog CSV](backlog/backlog.csv) and on the `tradeflow core` GitHub project board.

| When | What |
| --- | --- |
| 30 Nov | Kickoff meeting; repo and board ready |
| 30 Nov – 6 Dec (Sprint 1) | Skeleton running in Docker; database; sample data; core trade API; import pipeline with validation; trade list page; test plan and test cases; first CI checks |
| 6 Dec | Sprint 1 review: show what works, plan Sprint 2 |
| 7 – 12 Dec (Sprint 2) | Import page and form; all test suites; data quality reports; auto-deploy to staging; monitoring; bug hunt and fixes; test report |
| 13 Dec | Final demo and submission |

**Done so far**

- [x] Repository, board, labels and issue templates (#2, #3)
- [x] README and folder skeleton (#4)
- [x] Role-view architecture diagrams and the test strategy ([docs/](docs/))
- [ ] Docker Compose, database, sample data, CI (#7–#10)

**Next up**

- [ ] Trade API and import pipeline (#12–#19)
- [ ] Test plan, test cases and the first suites (#5, #6, #15, #24–#26)

**Decisions waiting on the team**

| Decision | Where |
| --- | --- |
| The import pipeline runs in-process, not as a service | [ADR-001](docs/adr/001-in-process-import-pipeline.md) |
| Validation rules live in one shared package | [ADR-002](docs/adr/002-shared-validation-rules.md) |
| Reject reasons are stable machine-readable keys | [ADR-003](docs/adr/003-stable-reject-reason-codes.md) |

All three are **proposed**. ADR-001 carries the most risk if it is wrong, because it
changes how the API and the pipeline connect.


## 14. Contributing

Full rules are in [CONTRIBUTING.md](CONTRIBUTING.md). The short version:

- `main` is protected. All changes go in through pull requests.
- Branch from `main` as `<type>/<issue#>-<short-name>`, e.g. `feature/12-trade-import`,
  `fix/31-duplicate-trade-id`.
- Commits follow [Conventional Commits](https://www.conventionalcommits.org/): `feat:`,
  `fix:`, `test:`, `docs:`, `ci:`, `chore:`.
- A PR needs **green CI and one approval** before it can merge. Use squash-and-merge and
  delete the branch afterwards.
- Link the issue in the PR description (`Closes #12`). Keep PRs small.
- **Definition of Done:** merged, tests passing in CI, acceptance criteria checked by QA,
  docs updated.

If a word or tool in this README is new to you, that is expected. Ask in the group chat or
comment on the issue. Nobody should be stuck for more than an hour without asking.
