# Performance tests — k6

Many users arrive at once, and every request is timed (TMS-34). CI runs them in the
`performance` workflow after every merge to `main`, and by hand from the Actions tab.

| Script | Scenario | Gate (k6 fails the run when missed) | Status |
| --- | --- | --- | --- |
| `list-trades.js` | 1,000 trades created first, then 50 users for 1 minute paging, filtering and searching the trade list | p95 under 500 ms for list and filter, under 800 ms for search; under 1% errors | Ready |
| `import-100k.js` | Upload a 100,000-row file once and time it | finishes within 120 s; every row accepted | Waits for `POST /imports` (TMS-22): stops with a clear message until then |

The thresholds are a first proposal, agreed in #34. Change them in the script's `options.thresholds`,
never by loosening them to let a slow change through.

## Run them

```bash
docker compose up --build -d --wait          # from the repo root
k6 run tests/performance/list-trades.js      # needs k6: https://grafana.com/docs/k6/latest/set-up/install-k6/
```

Without installing k6 (Windows, Docker Desktop):

```powershell
Get-Content tests/performance/list-trades.js | docker run --rm -i -e BASE_URL=http://host.docker.internal:8000 grafana/k6 run -
```

Shorter or heavier runs: `-e VUS=10 -e DURATION=20s`, or `-e SEED_TRADES=5000`.

For the import test, first generate the file: `python pipeline/sample_data/generate.py`
(writes `sample-data/trades_valid_100k.csv`, git-ignored).

## Reading the result

At the end k6 prints a summary. The lines that matter:

- `http_req_duration{name:list}` … `p(95)=…`: 95% of list requests were faster than this
- `http_req_failed`: the share of requests that failed (must stay under 1%)
- a ✗ next to a threshold means the gate failed, and k6 exits with an error

Each run creates its own trades (IDs starting with `K6`), so run it against a test database,
not one you care about.
