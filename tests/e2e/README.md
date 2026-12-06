# End-to-end tests — Playwright

A robot clicks through the real website, in a real browser, against a running stack.

| Scenario | Steps covered | Issue |
| --- | --- | --- |
| `create-trade.spec.ts` | Open the form, add a trade, see it in the list | #33 |
| `edit-trade.spec.ts` | Amend a trade and see the change in the list | #33 |
| `cancel-trade.spec.ts` | Cancel a trade and see the status change | #33 |
| `import.spec.ts` | Upload a file and read the reject reasons | #33 |

Run them:

```bash
cd frontend && npx playwright test ../tests/e2e
```

**Status: empty skeleton.** Tests land with #33.
