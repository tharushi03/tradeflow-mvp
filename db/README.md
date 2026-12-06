# Database — PostgreSQL schema and migrations

| Concern | Detail |
| --- | --- |
| Stack | PostgreSQL 16, SQLAlchemy, Alembic |
| Owner | Tharushi |
| Backlog | #8, #19, #20 |

## Tables

| Table | Purpose |
| --- | --- |
| `trades` | One row per trade. Cancelled trades stay with `status = 'CANCELLED'` |
| `import_runs` | One row per file import: who, when, accepted count, rejected count |
| `rejected_rows` | One row per rejected row, with the rule and reason that rejected it |
| `audit_log` | One row per change: who changed what, when, from which value to which |

## Migrations

```
db/
├── migrations/
│   ├── env.py
│   ├── script.py.mako
│   └── versions/       # numbered migration scripts
└── schema.sql          # reference schema, kept in sync with the migrations
```

Create a migration after changing a model:

```bash
cd backend && alembic revision --autogenerate -m "add trades table"
cd backend && alembic upgrade head
```

**Status: empty skeleton.** The schema and first migration land with #8.
