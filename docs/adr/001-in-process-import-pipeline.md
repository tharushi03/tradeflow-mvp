# ADR-001: The import pipeline runs in-process, not as a service

- **Status:** Proposed
- **Date:** 2026-12-06
- **Deciders:** Tharushi, Deshani, Zeenath, Jude

> **Update 2026-12-20:** the backend is now C#
> ([ADR-004](004-backend-in-csharp.md)). This decision still holds; the names and paths
> below were updated to the C# code.

## Context

TradeFlow has two halves that both touch trade data: the ASP.NET Core API and the import
pipeline. The pipeline reads a file, validates every row, and splits good rows from bad
ones. Three shapes were considered.

**In-process library.** The pipeline is a library (originally a Python package, now the C#
project `TradeFlow.Core`). The API references it and calls it directly. One process, one
database session, one transaction.

**Standalone worker.** The pipeline runs as its own process and writes to the database
directly. The API only records what happened.

**Separate service.** The pipeline is its own container. The API calls it over HTTP.

The team has three developers, one week of Sprint 2, and a demo on 13 December. The
decision determines who can be unblocked when, and who owns a failure when something goes
wrong at 2am before the demo.

## Decision

**The pipeline is a library called in-process by the API.**

The pipeline is the class library `server/src/TradeFlow.Core` (`Import/` and `Validation/`).
The API project references it and calls it directly. The API owns the HTTP request, the
`DbContext` and the transaction boundary; the library owns the file reading, the validation
rules and the row splitting. It has no web or database code of its own.

```
POST /imports
  └── TradeFlow.Api (import endpoint)
        ├── TradeFileReader.Read(bytes, fileName)    ← TradeFlow.Core
        ├── ImportValidator.Validate(parsedFile)     ← TradeFlow.Core: valid / rejected rows
        ├── save trades, rejected_rows, import_runs  ← TradeFlow.Data (EF Core)
        └── SaveChanges (one transaction)
```

## Consequences

**Easier**

- No network hop, no service discovery, no container-to-container auth between the API and
  the pipeline. One thing to deploy in the MVP.
- The pipeline and the API share one transaction. A failed import rolls back cleanly and
  leaves no half-written `import_runs` row.
- One stack trace. When an import fails, the error is in one log, in one place.
- Testing is simpler: the pipeline is callable from a unit test without a server, and
  reachable through the API for the end-to-end test. Both levels test the same code.
- Deshani does not have to build an HTTP client for the pipeline, and Tharushi does not
  have to build an API to test the pipeline.

**Harder**

- The pipeline cannot be scaled independently of the API. If a 100k-row import ever needs
  its own CPU budget, this design has to change.
- A long import blocks the request that started it. For the MVP's file sizes this is
  acceptable; it would not be for very large files. Revisit if the k6 test in #34 shows a
  problem.
- The API and the pipeline must agree on the database session. This is why
  [ADR-002](002-shared-validation-rules.md) exists.

**Why not the alternatives**

- *Standalone worker:* two writers to the same tables means coordinating the transaction
  boundary across processes, and the import summary would need to be written by the worker
  while the API wrote the request record. The failure modes are worse than the problem
  they solve at this scale.
- *Separate service:* adds HTTP, a client, a second deployment, a second health check and
  a second thing to break at the demo. The only thing it buys is independent scaling,
  which we do not need before 13 December.

## Revisit when

- The 100k-row import in #34 takes longer than the request timeout.
- The import needs to run on a schedule independent of user requests (#45, scheduled
  import from a mock broker API). If that happens, the worker shape becomes correct and
  this ADR should be superseded rather than amended.

## Related

- [ADR-002](002-shared-validation-rules.md) — one definition of the rules
- [ADR-003](003-stable-reject-reason-codes.md) — stable reason keys
- [`../role-views.md`](../role-views.md) — the four role views
