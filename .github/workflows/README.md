# CI/CD workflows

GitHub Actions workflows. Every one of these is a **quality gate**: if it fails, the pull
request cannot be merged and the change never reaches `main` or staging.

## Planned workflows

| Workflow | Trigger | Runs | Gate | Issue |
| --- | --- | --- | --- | --- |
| `lint-and-test.yml` | every pull request | `dotnet format`, build, xUnit unit + API tests with coverage; ESLint and build for the frontend | Format clean, no warnings, all tests pass, coverage ≥ 70% | #10 |
| `data-quality.yml` | every pull request | Not needed: the data quality checks (#27, #30) are xUnit tests in `lint-and-test.yml` | All checks pass | #27, #32 |
| `e2e.yml` | every pull request | Playwright | All specs pass | #32, #33 |
| `performance.yml` | merge to `main` | k6 | p95 latency under the agreed threshold | #32, #34 |
| `deploy-staging.yml` | merge to `main` | Docker build, deploy | Staging URL updates | #35 |
| `sonarqube.yml` | every pull request | SonarCloud | Quality gate passes | #37 |

## The daily loop

```
branch → push → open pull request → robots run every gate
       → one teammate approves → squash-merge → staging deploys
```

A failing step blocks the merge. That is the whole point of the pipeline.

## Rules

- A workflow never deploys when a test job failed. Use `needs:` to make the dependency explicit.
- Secrets live in GitHub Actions secrets, never in the workflow file.
- The first workflow lands with #10.

## Running the checks locally

```bash
docker compose up -d db      # PostgreSQL for the API tests
cd server
dotnet format whitespace . --folder --verify-no-changes
dotnet build TradeFlow.sln -c Release
dotnet test TradeFlow.sln -c Release --no-build -p:CollectCoverage=true   # fails under 70%
cd ..
cd frontend && npm ci && npm run lint && npm run build
```

**Status:** `lint-and-test.yml` is live (#10). The other workflows land with their issues.
