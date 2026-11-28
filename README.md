# Trade Management System (TMS)

A web application for recording, viewing and managing trade transactions. It imports trade data from external sources, validates it, and stores it in a database. Automated testing, data quality checks and a CI/CD pipeline stop defective changes from being deployed.

> Status: **Project kickoff (Nov 2026)**. MVP in progress.

---

## 1. Project overview

Trading teams need trade records they can trust. TMS gives users one place to:

- **Record** trades manually through a web form
- **View, search and filter** trades
- **Edit or cancel** trades, with every change in the audit log
- **Import** trade files (CSV/JSON) from external sources
- **Validate** each imported row and get a report of rejected rows with the reason for each one

Quality is a core feature of the project, not something added at the end. The project includes automated tests, data quality checks, performance tests, monitoring and a defect-reporting workflow.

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
| Row validation and rejection report | Rules listed in section 4 |
| Import history and audit log | Who imported what, when, and the result |
| Data quality checks | Nulls, duplicates, value ranges, freshness |
| Automated tests | Unit, API and UI end-to-end tests |
| CI/CD with quality gates | Merge and deploy are blocked when a gate fails |
| Performance tests | Import and trade-list endpoints |
| Monitoring | Request rate, errors, latency, import statistics |
| Defect reporting | GitHub Issues bug template, labels and triage |

### Stretch goals

- Scheduled import from a mock broker API
- Login with roles (trader / viewer)

### Out of scope

- Real market data, P&L calculation, settlement and multi-tenancy

## 4. Trade data model (draft)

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

## 5. Proposed architecture

```
 ┌──────────────┐   REST    ┌───────────────────┐         ┌──────────────────┐
 │  Next.js UI  │ ────────▶ │ FastAPI trade API │ ──────▶ │    PostgreSQL    │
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

## 6. Tech stack

| Layer | Technology |
| --- | --- |
| Frontend | Next.js, TypeScript |
| Backend API | Python, FastAPI |
| Import and validation | Pandas, Pydantic |
| Data quality | Great Expectations (or Pandera) |
| Database | PostgreSQL, Alembic migrations |
| Unit and API tests | Pytest, pytest-cov |
| UI E2E tests | Playwright |
| Performance tests | k6 |
| Containers | Docker, Docker Compose |
| CI/CD | GitHub Actions |
| Code quality | Ruff, ESLint, SonarCloud |
| Monitoring | Prometheus, Grafana |
| Project and defect tracking | GitHub Projects, GitHub Issues |

## 7. Repository structure

```
trade-management-system/
├── backend/            # FastAPI app: trade API
├── pipeline/           # import, validation, data quality checks
├── frontend/           # Next.js UI
├── tests/
│   ├── e2e/            # Playwright
│   └── performance/    # k6 scripts
├── db/migrations/      # Alembic
├── monitoring/         # Prometheus + Grafana config
├── sample-data/        # valid and invalid trade files
├── docs/               # architecture, test plan, decisions
├── .github/workflows/  # CI/CD
├── docker-compose.yml
└── README.md
```

## 8. Getting started

> To be completed once the skeleton is in place.

```bash
git clone https://github.com/<org>/trade-management-system.git
cd trade-management-system
cp .env.example .env
docker compose up --build
```

- UI: http://localhost:3000
- API docs: http://localhost:8000/docs
- Grafana: http://localhost:3001

## 9. Testing and quality

| Check | Tool | Runs | Gate |
| --- | --- | --- | --- |
| Lint | Ruff, ESLint | Every PR | No errors |
| Unit tests + coverage | Pytest | Every PR | All pass, coverage ≥ 70% (to confirm) |
| API tests | Pytest + HTTPX | Every PR | All pass |
| Data quality | Great Expectations | Every PR + every import | All expectations pass |
| UI E2E | Playwright | Every PR | All pass |
| Performance | k6 | Merge to `main` | p95 latency threshold (to confirm) |

**Defects** are reported on GitHub Issues using the *Bug* template (steps, expected, actual, severity, environment). Labels: `bug`, `severity:critical|major|minor`, `priority:high|low`. A bug is closed only after QA re-tests it.

## 10. Team

| Member | Role | Main responsibilities |
| --- | --- | --- |
| Tharushi | Data Engineer / DevOps / SE | Import pipeline, validation, DB schema, data quality, Docker, CI/CD, monitoring |
| Zeenath | QA Engineer | Test strategy, API/E2E/performance tests, defect workflow, quality gates |
| Deshani | Software Engineer | Trade API, business logic, frontend UI |

## 11. Contributing

- `main` is protected. All changes go in through pull requests.
- Branch from `main` as `<type>/<issue#>-<short-name>`, e.g. `feature/12-trade-import`, `fix/31-duplicate-trade-id`.
- Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/): `feat:`, `fix:`, `test:`, `docs:`, `ci:`, `chore:`.
- A PR needs **green CI and one approval** before it can merge. Use squash-and-merge and delete the branch afterwards.
- Link the issue in the PR description (`Closes #12`). Keep PRs small.
- **Definition of Done:** merged, tests passing in CI, acceptance criteria checked by QA, docs updated.
