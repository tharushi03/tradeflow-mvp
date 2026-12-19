# ADR-003: Reject reasons are stable machine-readable keys

- **Status:** Proposed
- **Date:** 2026-12-06
- **Deciders:** Tharushi, Zeenath, Jude

> **Update 2026-12-20:** the backend is now C#
> ([ADR-004](004-backend-in-csharp.md)). This decision still holds; the names and paths
> below were updated to the C# code.

## Context

When the pipeline rejects a row, it has to say why. That reason ends up in three places:
the `rejected_rows` table, the import page in the UI, and the test suite that asserts the
rejection was correct.

There are two ways to do this.

**Free text.** The reason is a human-readable sentence — "Quantity must be greater than
zero". Simple to write, and it reads well on the import page.

**Stable key plus a message.** The reason is an identifier — `non_positive_quantity` — and
a human-readable message is derived from it by looking the key up in a table.

The free-text version looks simpler. It causes three specific problems.

1. **Tests break on rewording.** A test asserting the reason is "Quantity must be greater
   than zero" fails when someone improves the wording to "Quantity must be a positive
   number". The test now fails for a reason that has nothing to do with correctness, and
   the temptation is to loosen the assertion until it passes.
2. **The UI cannot react differently.** "Cannot filter by reason" is not a requirement, but
   "sort the rejected rows by reason" and "show a count per reason" fall out for free with
   keys and are painful with sentences.
3. **The count-by-reason report is impossible.** Import summary shows accepted and
   rejected counts. Showing *why* they were rejected, grouped, requires grouping by a key.

## Decision

**A rejection is a stable key from a fixed enum. The message is derived, never stored as
the source of truth.**

```csharp
// server/src/TradeFlow.Core/Validation/RejectReason.cs
public enum RejectReason { MissingTradeId, DuplicateTradeId, InvalidTradeDate, ... }

public static string Key(this RejectReason reason) => reason switch
{
    RejectReason.MissingTradeId => "missing_trade_id",
    RejectReason.DuplicateTradeId => "duplicate_trade_id",
    RejectReason.InvalidTradeDate => "invalid_trade_date",
    RejectReason.InvalidSettlementDate => "invalid_settlement_date",
    RejectReason.MissingInstrument => "missing_instrument",
    RejectReason.InvalidSide => "invalid_side",
    RejectReason.NonPositiveQuantity => "non_positive_quantity",
    RejectReason.NonPositivePrice => "non_positive_price",
    RejectReason.InvalidCurrency => "invalid_currency",
    RejectReason.MissingCounterparty => "missing_counterparty",
    RejectReason.MissingTrader => "missing_trader",
};
```

The C# port kept every key exactly as it was, so stored data and the frontend did not
change. `missing_trade_id` was added for a row with no trade ID at all (adding a key is
allowed; renaming one is not).

The `rejected_rows` table stores the key in `reason_code`. The API returns the key. The
frontend holds a key-to-message map and renders the sentence. The tests assert on the key.

**The keys are frozen after 2 December 2026.** A key change after that date is a breaking
change: it needs a data migration for existing `rejected_rows`, and a release note.

## Consequences

**Easier**

- Tests assert on something that cannot change by accident. Rewording a message cannot
  break a test.
- The import page can group and count by reason without parsing text.
- Adding a rule means adding a key, not editing a sentence that six other things depend
  on.
- The enum gives QA a closed list to enumerate. A test can assert that every possible
  reason is reachable, which is a real check that every rule fires.

**Harder**

- One more layer. A reason key needs a message before a user sees it, so every key must
  have an entry in the frontend map. A missing entry is a visible bug, which is why the
  contract test in [ADR-002](002-shared-validation-rules.md) checks the map against the
  enum.
- The enum is a public contract with the stored data. Adding a key later is fine; renaming
  one is a migration.

**Why not free text with a separate machine field.** That is the same design with an extra
step — the free text becomes derived output rather than stored truth. Deriving it is what
removes the drift risk.

## Alternatives considered

- **Free-text reasons only.** Rejected, for the three reasons above.
- **Numeric codes.** Rejected. They are compact but unreadable in a report and in a test
  failure message, and they carry no meaning when read out of a database.

## Revisit when

- Imports from different source systems need to be distinguishable — then the key carries
  a source prefix, for example `broker_a:duplicate_trade_id`.

## Related

- [ADR-002](002-shared-validation-rules.md) — where the rules live
- [`../test-strategy.md`](../test-strategy.md) — how the keys are asserted
