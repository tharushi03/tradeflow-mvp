# Documentation

Everything that explains *why* the system is the way it is.

| Document | Purpose | Owner | Issue |
| --- | --- | --- | --- |
| `test-plan.md` | Test scope, levels, tools, entry and exit criteria | Zeenath | #5 |
| `test-cases.md` | Functional, validation and boundary cases, each traced to an acceptance criterion | Zeenath | #15 |
| `test-report.md` | Final results: coverage, performance, defects | Zeenath | #41 |
| `architecture.md` | Software architecture and component diagrams | Chamal | #46 |
| `data-pipeline.md` | How a file becomes stored and rejected rows | Chamal | #46 |
| `wbs.md` | Work breakdown structure | Chamal | #46 |
| [`adr/`](adr/) | Architecture decision records | All | — |

The documents above are written as their issues land. Only `adr/` exists so far.

## Conventions

- One document per file. Link to it from the root [README](../README.md).
- Documents use Markdown and are edited on a branch like any other change.
- An ADR is written when a decision is hard to reverse, not for routine choices.

**Status: empty skeleton.** Documents land with the issues listed above.
