# Contributing to TradeFlow

Thanks for working on TradeFlow. This page is the short version of the rules. The full
project context lives in the [README](README.md).

## The daily loop

```bash
git pull
git checkout -b feature/12-trade-import   # <type>/<issue#>-<short-name>
# ... write code, write tests ...
git commit -m "feat: add trade import endpoint"
git push -u origin feature/12-trade-import
```

Then open a pull request on GitHub and let the robots check it.

## Branches

- Branch from `main`, never from another feature branch.
- Name: `<type>/<issue#>-<short-name>`. Types: `feature`, `fix`, `test`, `docs`, `ci`, `chore`.
- Examples: `feature/12-trade-import`, `fix/31-duplicate-trade-id`.

## Commits

[Conventional Commits](https://www.conventionalcommits.org/):

```
feat: add CSV loader for trade imports
fix: reject trades whose settlement date precedes the trade date
test: cover the price validation rule
docs: describe the import pipeline
ci: add the data quality gate
chore: bump EF Core to 10.0.17
```

## Pull requests

- Link the issue in the description: `Closes #12`.
- Keep pull requests small. One topic per pull request.
- Fill in the [pull request template](.github/PULL_REQUEST_TEMPLATE.md).
- A pull request needs **green CI and one approval** from a teammate before it merges.
- Use **squash and merge**, then delete the branch.

## Definition of done

A task is done when all of these are true:

- [ ] The code is on `main` through a merged pull request.
- [ ] Tests pass in CI, and new behaviour has a test that fails without the change.
- [ ] The acceptance criteria on the issue are checked off.
- [ ] Documentation is updated, including the README if the setup changed.
- [ ] A reviewer has read the diff.

## Quality gates

| Check | Tool | Runs | Gate |
| --- | --- | --- | --- |
| Format and lint | `dotnet format`, .NET analyzers (warnings are errors), ESLint | Every pull request | No errors |
| Unit + API tests | xUnit, against a real PostgreSQL | Every pull request | All pass, line coverage at least 70% |
| Data quality | C# SQL checks: the suite on the trades table and a report per import | Every pull request (tests), every import (report) | All checks pass |
| UI end-to-end | Playwright | Every pull request | All pass |
| Performance | k6 | Merge to `main` | p95 latency under the threshold |

Run the backend gates yourself before you push (the database must be up for the API tests:
`docker compose up -d db`):

```bash
cd server
dotnet format whitespace . --folder --verify-no-changes   # prints nothing when the format is fine
dotnet build TradeFlow.sln -c Release                     # warnings fail the build
dotnet test TradeFlow.sln -c Release --no-build -p:CollectCoverage=true
```

A database change needs an EF Core migration (`dotnet ef migrations add <Name>`, see
[server/README.md](server/README.md#database-migrations)). Never edit a migration that has
already been applied.

A failing gate blocks the merge. If a gate is wrong, fix the gate in its own pull request —
never weaken it to let your change through.

## Reporting a defect

Open an issue from the [bug template](.github/ISSUE_TEMPLATE/bug.md). Include the steps to
reproduce, the expected result, the actual result, the severity and the environment. See
[section 10 of the README](README.md#10-defect-reporting) for the full triage process.

## Code of conduct

Be decent to each other. Review someone else's pull request every week — nobody works
alone, and every pull request is reviewed by someone else.

## Questions

Ask in the group chat, or comment on the issue. Nobody should be stuck for more than an
hour without asking.
