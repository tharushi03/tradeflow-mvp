# ADR-002: Validation rules live in one shared package

- **Status:** Proposed
- **Date:** 2026-12-06
- **Deciders:** Tharushi, Deshani, Zeenath

> **Update 2026-12-20:** the backend is now C#
> ([ADR-004](004-backend-in-csharp.md)). This decision still holds; the names and paths
> below were updated to the C# code.

## Context

The same ten field rules have to be enforced in three places:

1. The **API** — when a user creates a trade through the form.
2. The **pipeline** — when a trade arrives in an imported file.
3. The **frontend** — so the form can tell the user what is wrong before they submit.

The obvious implementation is for each side to write its own rules. That works right up
until the moment the three copies disagree, and then it fails quietly: the form accepts a
trade the API rejects, the pipeline accepts a row the API would have rejected, and the
import page reports a different set of failures from the one the user saw on the form.

Nobody would write three copies on purpose. It happens because each side writes its rules
at the same time, under deadline, and the copy is quicker than the conversation.

## Decision

**The rules, the schemas and the reject reasons live in one place, owned by Data
(Tharushi).** Originally the Python package `shared/`; now the C# project `TradeFlow.Core`:

```
server/src/TradeFlow.Core/Validation/
├── RawTrade.cs       # a trade as received, every field a string
├── TradeRules.cs     # the validation rules, each returning a reason
└── RejectReason.cs   # the reject-reason enum and its stable keys
```

Three rules keep it true:

1. **One definition.** A rule is written once. The API calls it, the pipeline calls
   it, the frontend mirrors it, the tests assert against it. There is no second copy to
   drift.
2. **Published before consumed.** The contract exists in `TradeFlow.Core` before the API route is
   written against it. This is gate G1 in the [role views](../role-views.md#4-pm-jude).
3. **Two approvals.** A change to `TradeFlow.Core` needs Tharushi and Deshani to agree. It changes
   the behaviour of three components at once.

**What the frontend does.** The frontend cannot use C# code. It mirrors the rules in
TypeScript, and a contract test asserts that the two agree. The API stays the authority:
the frontend check is a courtesy to the user, never the guarantee.

## Consequences

**Easier**

- One place to fix a rule. Fix it once and all three sides inherit it.
- The QA suite asserts against one source, so there is no question of which copy the
  tests are testing.
- The "the form accepted it but the API rejected it" class of bug is designed out rather
  than found.

**Harder**

- The API and the pipeline now depend on `TradeFlow.Core`, so it has to be usable from both.
  It must not reference either. It is a leaf project (no web, no database code).
- A rule change is now a cross-cutting change. It touches the API, possibly the frontend
  and the tests, and it needs two approvals. Slower to make, but the slow part is the
  dangerous part.
- Two languages means the frontend mirror is still a copy. The contract test is what keeps
  it honest, and that test has to actually run.

**Ownership.** Tharushi writes the rules because the pipeline is the strictest consumer of
them — a rule that rejects a valid edge case in an import is a data-loss bug. Deshani
reviews because the API is the user-facing consumer. Zeenath has a veto on behalf of the
test suite: if a rule cannot be asserted on unambiguously, it is not ready.

## Alternatives considered

- **Duplicated rules per component.** Rejected. This is the failure mode described above.
- **Rules only in the database, as constraints.** Rejected. `CHECK` constraints cannot
  produce a per-row reason, so the import page could not say *why* a row was rejected. The
  whole point of the reject report is lost.
- **JSON Schema as the shared definition.** Rejected as the primary form. It cannot express
  `settlement_date >= trade_date` or "not in the future" without extensions, and the
  cross-field rules are exactly where the real complexity is. A JSON Schema may still be
  published alongside for the file format itself.

## Revisit when

- A rule set needs to be reused by a client that is not C# and not JavaScript.
- The rules need versioning for backwards-compatible imports.

## Related

- [ADR-001](001-in-process-import-pipeline.md) — why the pipeline is in-process
- [ADR-003](003-stable-reject-reason-codes.md) — the reason keys
- [`../role-views.md`](../role-views.md#5-the-seam-contract--the-one-thing-we-all-share)
