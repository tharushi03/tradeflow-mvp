# Architecture decision records

A short note for each decision that was hard to reverse, so the reasoning survives the
people who made it.

## Format

```markdown
# ADR-001: <Decision title>

- **Status:** Proposed | Accepted | Superseded by ADR-0xx
- **Date:** YYYY-MM-DD
- **Deciders:** names

## Context
What forced the decision. The forces at play.

## Decision
What we decided, in one line.

## Consequences
What this makes easy, and what it makes hard.
```

## Index

| ADR | Title | Status | Date |
| --- | --- | --- | --- |
| [001](001-in-process-import-pipeline.md) | The import pipeline runs in-process, not as a service | Proposed | 2026-12-06 |
| [002](002-shared-validation-rules.md) | Validation rules live in one shared package | Proposed | 2026-12-06 |
| [003](003-stable-reject-reason-codes.md) | Reject reasons are stable machine-readable keys | Proposed | 2026-12-06 |
| [004](004-backend-in-csharp.md) | The backend is written in C# / .NET | Accepted | 2026-12-20 |

ADR-001 to 003 are **Proposed** — they are open for the team to agree or challenge. ADR-001
carries the most risk if it is wrong, because it changes how the API and the pipeline
connect.

