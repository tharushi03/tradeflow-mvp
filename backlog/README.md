# Backlog

The source CSV and the script that pushes it to GitHub as issues, labels, milestones and
project-board items.

| File | Purpose |
| --- | --- |
| [`backlog.csv`](backlog.csv) | The full backlog, one row per task |
| [`import_backlog.py`](import_backlog.py) | Imports the CSV into GitHub |

## How the CSV is structured

`ID, Task, Owner, Due, Status, Priority, Sprint, Epic, Done when`

- `ID` — `TMS-nn`. Also the GitHub issue number, so `TMS-04` is issue #4.
- `Owner` — a team member, or `All`.
- `Done when` — the acceptance criterion, copied into the issue body as a checklist.

## Re-running the importer

The importer creates issues, so it is not safe to re-run blindly. Use `--dry-run` first.

```bash
cd backlog
python import_backlog.py --repo tharushi03/tradeflow-mvp --dry-run
python import_backlog.py --repo tharushi03/tradeflow-mvp
```

It needs the GitHub CLI, logged in with project scope:

```bash
gh auth login
gh auth refresh -s project
```

**Status: live.** The backlog is imported and tracked on the `tradeflow core` project board.
