# Documentation

Everything that explains *why* the system is the way it is.

| Document | Purpose | Owner | Issue |
| --- | --- | --- | --- |
| [`role-views.md`](role-views.md) | The architecture from four role perspectives, with the technique at every step | Tharushi | #46 |
| [`test-strategy.md`](test-strategy.md) | The test plan: levels, techniques, traceability, entry and exit criteria | Zeenath | #5, #6, #15 |
| [`adr/`](adr/) | Architecture decision records | All | — |
| `test-plan.md` | Test scope, levels, tools, entry and exit criteria | Zeenath | #5 |
| `test-cases.md` | Functional, validation and boundary cases, each traced to an acceptance criterion | Zeenath | #15 |
| `test-report.md` | Final results: coverage, performance, defects | Zeenath | #41 |
| `architecture.md` | Software architecture and component diagrams | Chamal | #46 |
| `data-pipeline.md` | How a file becomes stored and rejected rows | Chamal | #46 |
| `wbs.md` | Work breakdown structure | Chamal | #46 |

`role-views.md` and `test-strategy.md` exist now and overlap deliberately with
`test-plan.md` and `architecture.md`. They are the **working draft**: the diagrams and the
plan that the rest of the team will build against. When `test-plan.md` (#5) and
`architecture.md` (#46) land, they should absorb this content rather than duplicate it.

## Conventions

- One document per file. Link to it from the root [README](../README.md).
- Documents use Markdown and are edited on a branch like any other change.
- Diagrams are Mermaid, so they render on GitHub with no extra tooling. Every diagram is
  validated with `mermaid.parse()` before it is committed.
- An ADR is written when a decision is hard to reverse, not for routine choices.

## Current state

| Document | Status |
| --- | --- |
| [`role-views.md`](role-views.md) | Draft — three open questions for the team meeting |
| [`test-strategy.md`](test-strategy.md) | Draft — levels and techniques agreed, thresholds still to confirm |
| [`adr/`](adr/) | Three ADRs proposed, none accepted yet |
| The rest | Written as their issues land |

