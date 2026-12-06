# Alembic migrations

Version-controlled schema changes. See [`../README.md`](../README.md) for the table list.

Rules:

- One migration per logical change. Never edit a migration that has already been applied.
- Every migration must apply cleanly to an empty database and to the previous release.
- The schema in `db/schema.sql` is updated in the same pull request.

```bash
cd backend && alembic upgrade head      # apply everything
cd backend && alembic downgrade -1      # roll back one step
```

**Status: empty skeleton.** The first migration lands with #8.
