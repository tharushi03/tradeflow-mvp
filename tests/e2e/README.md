# End-to-end tests — Playwright

A robot clicks through the real website, in a real browser, against a running stack (TMS-33).
CI runs them in the `e2e` job on every pull request (TMS-32).

| Spec | What it covers | Test cases |
| --- | --- | --- |
| `specs/trade-list.spec.ts` | The trade list: every column, search, side and status filters, back to page 1 on a new filter, the address keeps the filters, the "no trades match" message | TC-18-01 to TC-18-05, TC-18-07 |
| `create-trade.spec.ts` | Open the form, add a trade, see it in the list | with #23 |
| `edit-trade.spec.ts` | Amend a trade and see the change in the list | with #23 |
| `cancel-trade.spec.ts` | Cancel a trade and see the status change | with #29 |
| `import.spec.ts` | Upload a file and read the reject reasons | with #28 |

The other four specs come with their screens. Each test creates its own trades through the API
under a unique prefix, so it never depends on data from another test or an earlier run.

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
