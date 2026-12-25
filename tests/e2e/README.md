# End-to-end tests — Playwright

A robot clicks through the real website, in a real browser, against a running stack (TMS-33).
CI runs them in the `e2e` job on every pull request (TMS-32).

| Spec | What it covers | Status |
| --- | --- | --- |
| `specs/trade-list.spec.ts` | The trade list: every column, search, side and status filters, back to page 1 on a new filter, the address keeps the filters, "no trades match" | Ready |
| `specs/trade-lifecycle.spec.ts` | Create, amend and cancel a trade and see the result in the list: NEW, the new quantity and price with AMENDED, still listed as CANCELLED | Ready (the change is made through the API) |
| `specs/trade-lifecycle.spec.ts` › through the screen | The same journeys with the form and the cancel button | `fixme` until TMS-23 and TMS-29 |
| `specs/import.spec.ts` | Upload a file, read the counts and the reject reasons; a broken file imports nothing | `fixme` until TMS-22 and TMS-28 |

A `fixme` test is skipped and shown as "to do" in the report, so it reminds us without failing CI.
When its screen lands, fill in the steps written in its comment and remove `.fixme`.

Each test creates its own trades through the API under a unique prefix, so it never depends on
data from another test or an earlier run.

## Run them

```bash
docker compose up --build -d --wait     # from the repo root: database, API and website
cd tests/e2e
npm ci
npx playwright install chromium         # once
npx playwright test
npx playwright show-report              # after a failure: steps, screenshot and trace
```

Another stack (for example staging): `E2E_BASE_URL=https://... E2E_API_URL=https://... npx playwright test`.

## Rules

- No fixed waits (`waitForTimeout`): wait for something on the page instead.
- No retries: a flaky test is fixed, not retried.
- On failure the screenshot and trace are kept (CI uploads them as the `playwright-report` artifact).
