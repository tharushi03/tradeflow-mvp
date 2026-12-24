# Role views — the same architecture, four perspectives

Four people, one system. Each of us looks at TradeFlow from a different seat, and each of
us is accountable for a different kind of failure. This document draws the same system four
times so that nobody is surprised by a piece of it they were not shown.

**Who reads what**

| View | Owner | Read it for |
| --- | --- | --- |
| [1. Data / DevOps](#1-data--devops-tharushi) | Tharushi | How a file becomes stored rows, and what proves each step is correct |
| [2. SE](#2-se-deshani) | Deshani | How the API and UI are built, and the seams the pipeline plugs into |
| [3. QA](#3-qa-zeenath) | Zeenath | What is tested, at which level, with which technique |
| [4. PM](#4-pm-jude) | Jude | The dependency chain, the gates, and the risk of running out of time |

Chamal is the product owner: the acceptance criteria and the priority order come from him.

Companion document: [`test-strategy.md`](test-strategy.md) holds the detailed test plan.
Decisions are recorded in [`adr/`](adr/).

---

## The shared mental model

Everything else in this document is a lens over this one picture. Read this first; the four
views below are the same five boxes seen from different angles.

```mermaid
flowchart LR
    USER["User<br/>browser"]
    UI["Frontend<br/>Next.js + TypeScript<br/><b>Deshani</b>"]
    API["Backend API<br/>ASP.NET Core<br/><b>Deshani</b>"]
    PIPE["Import pipeline<br/>load → normalise → validate → split<br/><b>Tharushi</b>"]
    DB[("PostgreSQL<br/>trades · import_runs<br/>rejected_rows · audit_log<br/><b>Tharushi</b>")]

    USER -->|"REST + JSON"| UI
    UI -->|"REST + JSON"| API
    API -->|"in-process call"| PIPE
    PIPE -->|"EF Core"| DB
    API -->|"EF Core"| DB

    classDef ui fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef data fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef user fill:#f1f5f9,stroke:#475569,color:#1e293b
    class UI,API ui
    class PIPE,DB data
    class USER user
```

**The one architectural decision everything hangs off:** the import pipeline is a **library
inside the API process**, not a separate service. Deshani's `POST /imports` endpoint calls
`pipeline.run_import()` in the same interpreter, sharing one database session and one
transaction. See [ADR-001](adr/001-in-process-import-pipeline.md).

This is why the dependency runs the way it does: the pipeline cannot be finished and tested
until the shared contracts exist, and those contracts are cheaper to write once than to
reconcile twice.

---

## 1. Data / DevOps (Tharushi)

**My job:** take a file nobody trusts, and turn it into rows I do trust — or say clearly
why not. Also the Docker, the CI, the monitoring.

```mermaid
flowchart TB
    FILE["Trade file<br/>CSV or JSON<br/><i>sample-data/</i>"]

    subgraph PIPE["pipeline/"]
        LOAD["1 · Loader<br/><b>sniff format, read rows</b>"]
        NORM["2 · Normaliser<br/><b>map columns, coerce types</b>"]
        VAL["3 · Validator<br/><b>rule engine — one reason per row</b>"]
        SPLIT["4 · Splitter<br/><b>valid rows / rejected rows</b>"]
        DQ["5 · Data quality<br/><b>C# SQL checks</b>"]
    end

    DB[("PostgreSQL<br/>trades · rejected_rows · import_runs")]
    REPORT["Reject report<br/><b>row + reason</b>"]

    FILE --> LOAD --> NORM --> VAL --> SPLIT
    SPLIT -->|"accepted"| DB
    SPLIT -->|"rejected + reason"| REPORT
    SPLIT --> DQ
    DB --> DQ

    classDef data fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef neutral fill:#f1f5f9,stroke:#475569,color:#1e293b
    classDef sink fill:#fef3c7,stroke:#b45309,color:#78350f
    class LOAD,NORM,VAL,SPLIT,DQ data
    class FILE neutral
    class DB,REPORT sink
```

**The technique applied at each step** — and what each one catches that the others cannot.

| # | Stage | Technique | Catches |
| --- | --- | --- | --- |
| 1 | Loader | **Golden file** — known-answer tests on `trades_valid_20.csv` and `trades_invalid.csv` | Wrong column order, wrong delimiter, dropped trailing row |
| 2 | Normaliser | **Table-driven** column-mapping tests + **property-based** (FsCheck) over type coercion | `"500"` silently becoming `500.0`, `""` becoming `None` |
| 3 | Validator | **Boundary value analysis** on dates and numbers, **equivalence partitioning** on enums, **property-based** over generated rows | `settlement_date == trade_date` treated as invalid; `price = 0` slipping through |
| 4 | Splitter | **Reconciliation invariant** — `accepted + rejected == rows read`, always; **metamorphic** — permuting the file's row order must not change the counts | A row silently dropped between read and split |
| 5 | Data quality | **Data quality suite** (C# SQL checks) on the `trades` table — nulls, uniqueness, ranges, freshness | Two trades sharing an ID; a column that drifts after the code is written |
| Persist | Write path | **Integration** against real Postgres (Testcontainers); **idempotency** — the same file twice must not double-insert | A migration that works on SQLite and breaks on Postgres |
| Whole | Performance | **k6** — 100,000-row import; **soak** — repeated imports do not leak | The import is correct but takes 40 minutes |

**What I hand to SE, and when.** The rules, the reasons and the schemas are the contract. I
publish them in `TradeFlow.Core` before the API is written against them — see
[the seam contract](#5-the-seam-contract--the-one-thing-we-all-share).

---

## 2. SE (Deshani)

**My job:** the screens and the API, and the contracts the pipeline and the UI both depend
on. The UI is a client of the API, never a second source of truth.

```mermaid
flowchart TB
    BROWSER["Browser"]

    subgraph FE["frontend/ — Next.js"]
        LIST["Trade list<br/><b>search · filter · paginate</b>"]
        FORM["Trade form<br/><b>create / amend</b>"]
        CANCEL["Cancel action<br/><b>confirm step</b>"]
        IMP["Import page<br/><b>upload · counts · reasons</b>"]
    end

    subgraph BE["server/src/TradeFlow.Api — ASP.NET Core"]
        RT["Routes<br/><b>/trades · /imports</b>"]
        SVC["Services<br/><b>business rules, audit</b>"]
        SCH["Schemas<br/><b>C# records</b>"]
        REPO["Repositories<br/><b>EF Core</b>"]
    end

    PIPE["pipeline/<br/><b>called in-process</b>"]
    DB[("PostgreSQL")]

    BROWSER --> LIST & FORM & CANCEL & IMP
    LIST & FORM & CANCEL & IMP -->|"REST + JSON"| RT
    RT --> SVC --> REPO --> DB
    RT -->|"POST /imports"| PIPE
    PIPE --> DB
    SCH -.->|"shared"| RT
    SCH -.->|"shared"| PIPE

    classDef ui fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef data fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef neutral fill:#f1f5f9,stroke:#475569,color:#1e293b
    class LIST,FORM,CANCEL,IMP,RT,SVC,SCH,REPO ui
    class PIPE data
    class DB,BROWSER neutral
```

**The technique applied at each layer.**

| Layer | Technique | Catches |
| --- | --- | --- |
| Schemas | **Contract tests** against the shared models — the API and the pipeline must accept and reject exactly the same rows | The form allows `quantity = -5` because the browser rule and the API rule drifted apart |
| Services | **Table-driven unit tests**; **state-transition** tests for `NEW → AMENDED → CANCELLED` | A cancelled trade can be amended back to `NEW` |
| Routes | **OpenAPI response validation** — every response body validated against the published schema | A field renamed in code but not in the contract |
| Repositories | **Integration** against real Postgres via Testcontainers | SQL that passes on SQLite and fails on Postgres |
| Frontend | **Component tests** for forms; **E2E** for the journeys that matter | A form that validates but does not show *which* field failed |
| Contract with the pipeline | **Consumer-driven** — the pipeline's output is asserted against the API's published response shape | The import endpoint returns counts under a different key than the import page reads |

**What I need from Data, and when.** The shared schemas and the reject reasons. If I write
the trade model myself and Data writes a second one, we will spend Sprint 2 finding out
which one the database actually used.

**What I hand back.** The published OpenAPI schema is the contract the frontend and the
tests are written against. The UI never invents a validation rule — it mirrors the API.

---

## 3. QA (Zeenath)

**My job:** decide what "working" means before it is built, then prove it. The plan
overlays the test levels onto the components — the SE side first, the data pipeline side
alongside it, since both are reached through the same API.

```mermaid
flowchart TB
    subgraph L["Test levels — cheapest at the bottom, most convincing at the top"]
        L5["L5 · E2E<br/><b>Playwright</b><br/>critical journeys only"]
        L4["L4 · API<br/><b>xUnit + WebApplicationFactory</b>"]
        L3["L3 · Integration<br/><b>Testcontainers — real Postgres</b>"]
        L2["L2 · Component<br/><b>loader · normaliser · splitter</b>"]
        L1["L1 · Unit<br/><b>domain rules · validators</b>"]
    end

    SE["SE side<br/><b>routes · services · schemas · UI</b>"]
    DATA["Data side<br/><b>loaders · validators · split · DQ</b>"]
    SE --> L5 & L4 & L3 & L1
    DATA --> L4 & L3 & L2 & L1
    L5 -.->|"flows through both"| DATA

    classDef qa fill:#f3e8ff,stroke:#7e22ce,color:#581c87
    classDef ui fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef data fill:#dcfce7,stroke:#15803d,color:#14532d
    class L1,L2,L3,L4,L5 qa
    class SE ui
    class DATA data
```

**How the levels divide between the two sides.**

| Level | SE side | Data pipeline side | Gate |
| --- | --- | --- | --- |
| L1 Unit | Business rules, state transitions | Each validation rule in isolation, one reason per rule | Every PR, coverage ≥ 70% |
| L2 Component | Schemas, serialisation | Loader, normaliser, splitter, reconciliation invariant | Every PR |
| L3 Integration | Repositories, transactions | Write path, idempotency, rejected-row persistence | Every PR, real Postgres |
| L4 API | Every endpoint, happy path **and** error case | `POST /imports` end to end: counts and reasons | Every PR |
| L5 E2E | Create, amend, cancel, import journeys | The import journey as a user sees it | Every PR |
| L6 Non-functional | Latency of list and trade endpoints | 100k-row import; soak | Merge to `main` |

**The techniques I add on top of the levels.** A level says *where*; a technique says *how*.

| Technique | Where | Why it earns its place |
| --- | --- | --- |
| **Risk-based prioritisation** | Every level | We will not test everything equally. Rank by damage: wrong trades stored > import rejected > slow page |
| **Traceability matrix** | L1–L5 | Every acceptance criterion must map to a test, or it is not verified |
| **Mutation testing** | L1 and L2 | Coverage at 70% can still be theatre. Mutating a validator must break a test, or the validator is not really tested |
| **Metamorphic testing** | L2, L3 | Permuting row order must not change the counts. This catches bugs no example-based test would |
| **Boundary value analysis** | L1, L4 | `settlement_date` equal to `trade_date`; `quantity` at exactly 1; `price` at exactly 0.01 |
| **State-transition testing** | L1, L4, L5 | The legal paths through `NEW → AMENDED → CANCELLED`, and the illegal ones that must be refused |
| **Negative and malformed input** | L1, L2, L4 | Empty file, header-only file, wrong headers, embedded newline, wrong encoding, BOM, a single enormous cell |
| **Exploratory charters** | L5 | Time-boxed sessions on the import page. This is where we find the requirements nobody wrote down |
| **Flaky-test quarantine** | CI | A test that fails intermittently is a broken test. It gets quarantined and fixed, not re-run until green |

**Entry and exit criteria.** Entry: acceptance criteria exist and the API contract is
published. Exit: every Must acceptance criterion has a passing test, no critical or major
defect is open, and the mutation score clears its threshold.

**The order of work.** L1 and L2 first, because a bug found in a unit test costs minutes;
the same bug found in E2E costs hours. E2E is the smallest slice, not the first one.

---

## 4. PM (Jude)

**My job:** make sure the right thing gets built in the right order, and that we know the
moment we are in trouble.

The dependency chain is the whole story. **Data defines the contracts, SE builds against
them, QA verifies both, PM holds the line on the gates.**

```mermaid
flowchart LR
    D["Data / DevOps<br/><b>Tharushi</b><br/><i>rules · schemas · reasons</i>"]
    S["SE<br/><b>Deshani</b><br/><i>API · UI · shared models</i>"]
    Q["QA<br/><b>Zeenath</b><br/><i>plan · cases · suites</i>"]
    P["PM<br/><b>Jude</b><br/><i>board · gates · demo</i>"]
    C["Chamal<br/><b>Product Owner</b><br/><i>acceptance criteria</i>"]

    C -->|"acceptance criteria"| D & S & Q
    D -->|"published contracts"| S
    S -->|"working API"| Q
    Q -->|"verified"| P
    P -->|"prioritised next work"| D & S & Q

    classDef data fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef ui fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef qa fill:#f3e8ff,stroke:#7e22ce,color:#581c87
    classDef pm fill:#ffedd5,stroke:#c2410c,color:#7c2d12
    classDef po fill:#f1f5f9,stroke:#475569,color:#1e293b
    class D data
    class S ui
    class Q qa
    class P pm
    class C po
```

**Sequenced across the two sprints.**

```mermaid
gantt
    dateFormat YYYY-MM-DD
    axisFormat %d %b
    title TradeFlow delivery sequence
    section Sprint 1
    Shared contracts, rules, reasons        :done,    c1, 2026-11-30, 3d
    DB schema and EF Core migration          :active,  c2, 2026-12-01, 2d
    Sample data generator                   :active,  c3, 2026-12-01, 3d
    Trade API create and list               :         c4, 2026-12-03, 3d
    Import pipeline with validation         :         c5, 2026-12-03, 3d
    Test plan and acceptance criteria       :crit,   c6, 2026-11-30, 4d
    First CI gate                           :         c7, 2026-12-03, 2d
    section Sprint 2
    API update, cancel, audit log           :         c8, 2026-12-07, 3d
    Import endpoint and history             :         c9, 2026-12-08, 2d
    Full test suites and data quality       :crit,   c10, 2026-12-07, 5d
    Staging deploy and monitoring           :         c11, 2026-12-10, 3d
    Demo preparation                        :crit,   c12, 2026-12-11, 2d
    Final demo                              :milestone, c13, 2026-12-13, 0d
```

**The gates.** A gate is a check that must pass or the change is blocked.

| Gate | When | What must be true | Blocks |
| --- | --- | --- | --- |
| G1 Contract published | Before SE writes a route | Shared models and reject reasons exist and are reviewed | API work |
| G2 CI green | Every PR | Lint, unit, API and data checks all pass | Merge |
| G3 Coverage floor | Every PR | Coverage ≥ 70% | Merge |
| G4 Mutation score | Sprint 2 | Validators and services are genuinely covered | Release |
| G5 Staging green | Before the demo | End-to-end journeys pass on the deployed stack | Demo |
| G6 No open critical or major defects | Before the demo | Defect list is clean | Demo |

**The risks I am carrying, and what I do about each.**

| Risk | Impact | Trigger to watch | Mitigation |
| --- | --- | --- | --- |
| Shared contracts land late | SE blocked, Sprint 2 slips | Contracts not published by 2 Dec | G1 gate; publish rules in `TradeFlow.Core` before any route |
| Frontend and backend rules drift | Form accepts what the API rejects | A rule exists in one place only | One shared rule source; contract tests in CI |
| Test suites written after the code | Bugs found late, no time to fix | QA starts on 4 Dec | Zeenath drafts cases from acceptance criteria in Sprint 1, in parallel |
| Demo scope grows | Nothing finishes | New scope accepted after 6 Dec | Scope frozen at the 6 Dec review |
| Performance unknown until late | Demo import takes minutes | 100k import over 60s in a prototype | k6 script written early, not at the end |

**What I ask of each role.** Tharushi: contracts by 2 Dec. Deshani: API schema published
before QA writes L4. Zeenath: acceptance criteria traced to tests before the 12 Dec
review. Chamal: scope frozen after 6 Dec.

---

## 5. The seam contract — the one thing we all share

This is the single highest-leverage diagram in the document. Three things must live in one
place, owned by Data, consumed by everyone:

```mermaid
flowchart TB
    subgraph SHARED["TradeFlow.Core — one source of truth"]
        MODELS["Trade models<br/><b>C# records</b>"]
        RULES["Validation rules<br/><b>the ten field rules</b>"]
        REASONS["Reject reasons<br/><b>enum, stable keys</b>"]
    end

    API["Backend API<br/><b>Deshani</b>"]
    PIPE["Import pipeline<br/><b>Tharushi</b>"]
    UI["Frontend form<br/><b>Deshani</b>"]
    TESTS["Test suites<br/><b>Zeenath</b>"]

    MODELS --> API & PIPE & UI & TESTS
    RULES --> API & PIPE & TESTS
    REASONS --> API & PIPE & UI & TESTS

    classDef shared fill:#fef9c3,stroke:#a16207,color:#713f12
    classDef ui fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef data fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef qa fill:#f3e8ff,stroke:#7e22ce,color:#581c87
    class MODELS,RULES,REASONS shared
    class API,UI ui
    class PIPE data
    class TESTS qa
```

**The three rules that keep it true**

1. **One definition.** A validation rule is written once, in `TradeFlow.Core`. The API calls it, the
   pipeline calls it, the frontend mirrors it, the tests assert against it. Nobody writes a
   second copy.
2. **Stable reject reasons.** A rejection is a machine-readable key (`non_positive_quantity`),
   never free text. The import page renders the key; the tests assert on it. A reason that
   changes wording does not break anything.
3. **Published before consumed.** The contract exists in `TradeFlow.Core` before the API route is
   written against it. This is gate **G1**.

**Why this matters more than it looks.** Every one of the four views above depends on this
box existing. Data publishes it, SE builds on it, QA verifies against it, PM gates on it.
If it is skipped, the same ten rules get written three times, and three times is where
they start to disagree.

---

## 6. The dependency chain, in order

The chain is not strictly sequential — Data, SE and QA overlap in Sprint 1. But the
*direction* of the arrows never changes.

```mermaid
sequenceDiagram
    autonumber
    participant C as Chamal · Product Owner
    participant D as Tharushi · Data
    participant S as Deshani · SE
    participant Q as Zeenath · QA
    participant P as Jude · PM

    Note over C: Acceptance criteria<br/>for every Must story
    C->>D: Rules, schemas, reject reasons
    C->>S: Endpoints and screens needed
    C->>Q: Criteria to test against

    D->>D: Publish TradeFlow.Core contracts
    D-->>S: Schemas + rules + reasons<br/><b>G1 — SE unblocked</b>
    D-->>Q: Rules + sample files to test

    S->>S: Build routes against TradeFlow.Core
    S-->>Q: Published OpenAPI schema
    Q->>Q: Write L1 and L2 while SE builds L4
    Q-->>D: Failing validation case found

    D->>S: Fix lands in TradeFlow.Core, API inherits it
    D-->>Q: Rule suite green
    S-->>P: Deployable build
    Q->>P: All gates green
    P-->>C: Demo evidence
```

**The overlap that saves Sprint 2.** Zeenath does not start testing on 7 Dec when the code
is ready. Zeenath drafts the test cases and the L1/L2 suites against the published
contracts during Sprint 1, then runs L4 and L5 against the real API. That is why the
test plan is a Sprint 1 deliverable and not a Sprint 2 one.

---

## Decisions this document implies

| Decision | ADR | Status |
| --- | --- | --- |
| The pipeline runs in-process, not as a service | [ADR-001](adr/001-in-process-import-pipeline.md) | Proposed |
| Validation rules live in one shared package | [ADR-002](adr/002-shared-validation-rules.md) | Proposed |
| Reject reasons are stable machine-readable keys | [ADR-003](adr/003-stable-reject-reason-codes.md) | Proposed |

**Open questions for the team meeting**

1. Who owns `TradeFlow.Core`? Proposed: Tharushi writes it, Deshani reviews it, changes need two
   approvals.
2. Do we freeze the reject-reason keys after 2 Dec? Proposed: yes — a key change is then a
   breaking change requiring a migration.
3. Is the mutation-score gate realistic in the time we have? Proposed: measure it in
   Sprint 2 but do not block the demo on it. Coverage blocks; mutation reports.
