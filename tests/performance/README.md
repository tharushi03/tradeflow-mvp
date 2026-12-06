# Performance tests — k6

Pretend many users arrive at once, and time it.

| Script | Scenario | Issue |
| --- | --- | --- |
| `list-trades.js` | 50 virtual users paging and filtering the trade list | #34 |
| `import-100k.js` | Import a 100,000-row file and measure throughput | #34 |

Run them:

```bash
k6 run tests/performance/list-trades.js
```

The report must show p95 latency and the error rate. The merge-to-`main` gate is a p95
threshold — the exact value is confirmed in #34.

**Status: empty skeleton.** Scripts land with #34.
