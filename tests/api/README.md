# API tests — Pytest + HTTPX

The backend tested from the outside, the way a user's app would call it. Every endpoint
needs a happy-path test and an error-case test.

| Suite | Covers | Owner | Issue |
| --- | --- | --- | --- |
| `test_trades.py` | Create, list, get, amend, cancel | Zeenath | #26 |
| `test_imports.py` | Upload and import history | Zeenath | #26 |

Run them:

```bash
cd backend && pytest tests/api
```

**Status: empty skeleton.** Tests land with #26.
