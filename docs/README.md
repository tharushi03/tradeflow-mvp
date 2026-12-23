# Documentation

Everything that explains *why* the system is the way it is.

| Document | Purpose | Owner | Issue |
| --- | --- | --- | --- |
| [`role-views.md`](role-views.md) | The architecture from four role perspectives, with the technique at every step | Tharushi | #46 |
| [`test-plan.md`](test-plan.md) | The one-page test plan: scope, levels, tools, environments, entry and exit criteria | Zeenath | #5 |
| [`test-strategy.md`](test-strategy.md) | The detail behind the plan: each test level and technique, with examples | Zeenath | #5 |
| [`adr/`](adr/) | Architecture decision records | All | — |
| [`test-cases.md`](test-cases.md) | Functional, validation and boundary cases, each traced to an acceptance criterion | Zeenath | #15 |
| `test-report.md` | Final results: coverage, performance, defects | Zeenath | #41 |
| `architecture.md` | Software architecture and component diagrams | Chamal | #46 |
| `data-pipeline.md` | How a file becomes stored and rejected rows | Chamal | #46 |
| `wbs.md` | Work breakdown structure | Chamal | #46 |

`test-plan.md` is the short plan and `test-strategy.md` the detail behind it; the plan links
to the strategy instead of repeating it. `role-views.md` overlaps deliberately with
`architecture.md`: when `architecture.md` (#46) lands, it should absorb that content rather
than duplicate it.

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
| [`test-plan.md`](test-plan.md) | Agreed for Sprints 1 and 2; reviewed at each sprint review |
| [`test-strategy.md`](test-strategy.md) | Levels and techniques agreed; the k6 thresholds are set in #34 |
| [`adr/`](adr/) | Three ADRs proposed, none accepted yet |
| The rest | Written as their issues land |

