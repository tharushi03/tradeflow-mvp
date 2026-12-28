# Exploratory testing session 1

TMS-38. A time-boxed session against the local stack (`docker compose up`), looking for the
problems nobody wrote a requirement for. Every defect is logged with steps, severity and a
screenshot (AC-38.1).

| | |
| --- | --- |
| Date | 25 December 2026 |
| Build | `main` at `cc50d1a` (after TMS-27, TMS-30 and TMS-32), local Docker stack |
| Time box | 60 minutes |
| Tools | Browser, the API called directly, the trade list page |

## Charters

1. **Trade API, edge-case input.** Explore `POST` and `PUT /trades` with very long text, extreme
   numbers, odd dates and wrong types, to find input that gets past the rules or crashes the API.
2. **Trade list API.** Explore `GET /trades` with odd paging, filters and search text, to find
   wrong results or crashes.
3. **Website.** Explore the pages and links a first-time user would click.

Limitation: in this session's browser the trade list page could not call the API on another
port, so the screens were explored without data. The list page itself is covered by the
Playwright tests (TMS-32/33), which pass.

## Notes

| # | What I tried | What happened | Result |
| --- | --- | --- | --- |
| 1 | `POST /trades` with a 40-character instrument | HTTP 500, empty body | **Bug 1** |
| 2 | Same with a 70-character trade ID, 200-character counterparty, 100-character trader | HTTP 500 each time | **Bug 1** |
| 3 | `PUT /trades/{id}` with a 100-character trader | HTTP 500 | **Bug 1** |
| 4 | Quantity `0.00001` | HTTP 500 | **Bug 2** |
| 5 | Price `19.1234567891` | 201, response shows `19.1234567891`; stored value is `19.123457` | **Bug 3** |
| 6 | Click "+ New trade", "Import file", or a trade ID in the list | 404 "This page could not be found" | **Bug 4** |
| 7 | Quantity `1e30` | 422, but the message says "must be greater than 0" | **Bug 5** |
| 8 | Trade date `0001-01-01` | 201, a trade dated year 1 is stored | **Bug 6** |
| 9 | `GET /imports/abc/quality`, `DELETE` and `PATCH /trades/{id}` | 404 / 405 with an empty body | **Bug 7** |
| 10 | Quantity `1` sent as a number, side sent as the number `1` | 422 `invalid_side`: correct | OK |
| 11 | Empty body, `[]` as body | 422 with a clear message | OK |
| 12 | Trader in Sinhala (`නිමල්`) | Saved and returned correctly | OK |
| 13 | Trade ID with spaces around it | Trimmed, saved | OK |
| 14 | `GET /trades?page=0`, `page_size=1000`, `page_size=abc`, `side=buy`, `date_from=2026-13-45` | 422 naming the parameter | OK |
| 15 | `GET /trades?q=%` and `q=_` | No false matches: wildcards are escaped | OK |
| 16 | `GET /trades?page=99999999`, a 5,000-character `q` | 200, empty page, no crash | OK |
| 17 | Amend after cancel | 409 with a clear message | OK |
| 18 | `DELETE /trades/{id}` | 405, the trade still exists | OK |
| 19 | `GET /data-quality` after all of the above | All 8 checks pass | OK |
| 20 | `GET /trades?colour=red` (unknown filter) | 200, the filter is ignored | Question A |
| 21 | Amend with no change at all | 200, status becomes AMENDED | Question B |
| 22 | Trade IDs `X-dup` and `X-DUP` | Both accepted as different trades | Question C |
| 23 | `date_from` after `date_to` | 200, empty list | Question D |

## Defects

Ready to paste into GitHub with the **Bug report** template. Attach the screenshot named on each one.

### Bug 1: Text longer than its database column crashes the API with 500

- **Severity:** major (a user gets a server error instead of a message; also hits imports)
- **Steps:**
  1. `POST http://localhost:8000/trades` with a valid trade, but `"instrument"` set to 40 characters.
  2. Repeat with a 70-character `trade_id`, a 200-character `counterparty`, a 100-character `trader`.
  3. `PUT /trades/{id}` with a 100-character `trader`.
- **Expected:** 422 with an error on the field that is too long.
- **Actual:** HTTP 500 with an empty body.
- **Cause:** the rules have no length limits, but the columns do (`instrument` 32,
  `trade_id` 64, `counterparty` 128, `trader` 64), so the database refuses the row.
- **Fix idea:** add max-length rules to `TradeRules` with a new reason key (for example
  `too_long`), so the API, the import and the form all reject it the same way.
- **Screenshot:** `screenshots/bug-1-long-text-500.jpg`

### Bug 2: A quantity with more than 4 decimals crashes the API with 500

- **Severity:** major
- **Steps:** `POST /trades` with a valid trade and `"quantity": "0.00001"`.
- **Expected:** 422 on `quantity`, or the value stored as sent.
- **Actual:** HTTP 500, empty body.
- **Cause:** the rule only checks "greater than 0". The `quantity` column keeps 4 decimals,
  so `0.00001` becomes `0.0000` and breaks the `quantity > 0` constraint.
- **Screenshot:** `screenshots/bug-2-tiny-quantity-500.jpg`

### Bug 3: Prices with more than 6 decimals are rounded without telling the user

- **Severity:** major (stored data differs from what the API confirmed)
- **Steps:**
  1. `POST /trades` with `"price": "19.1234567891"`.
  2. `GET /trades/{trade_id}`.
- **Expected:** 422 (too many decimals), or the create response shows the value actually stored.
- **Actual:** the create response says `19.1234567891`; the stored trade says `19.123457`.
  The same happens to quantities with more than 4 decimals (for example `1.23456`).
- **Fix idea:** one rule for both: "at most 4 decimals for quantity, 6 for price", with a reason key.
- **Screenshot:** `screenshots/bug-3-price-rounded.jpg`

### Bug 4: "+ New trade", "Import file" and trade ID links open a 404 page

- **Severity:** minor (the screens are planned: TMS-23 and TMS-28)
- **Steps:** open `/trades`, click "+ New trade", "Import file", or any trade ID.
- **Expected:** the form, the import page, or a trade's details.
- **Actual:** "404 This page could not be found".
- **Fix idea:** until the screens exist, hide the buttons or show "coming soon", so the demo
  does not hit a dead end.
- **Screenshot:** `screenshots/bug-4-new-trade-404.jpg`

### Bug 5: A huge quantity gets a misleading error message

- **Severity:** minor
- **Steps:** `POST /trades` with `"quantity": "1e30"`.
- **Expected:** a message saying the number is too large.
- **Actual:** 422 `non_positive_quantity`: "Quantity must be a number greater than 0."
- **Screenshot:** not needed (copy the response body into the issue).

### Bug 6: No lower limit on the trade date

- **Severity:** minor
- **Steps:** `POST /trades` with `"trade_date": "0001-01-01"`, `"settlement_date": "0001-01-03"`.
- **Expected:** rejected as an impossible date (agree a limit, for example nothing before 2000).
- **Actual:** 201, a trade dated year 1 is stored and shown in the list.
- **Note:** needs a decision from Chamal (product owner) before it is fixed.

### Bug 7: Some error responses have an empty body

- **Severity:** minor
- **Steps:** `GET /imports/abc/quality`; `DELETE /trades/{id}`; `PATCH /trades/{id}`.
- **Expected:** a JSON body with `detail`, like every other error.
- **Actual:** 404 / 405 with no body. The 500s in bugs 1 and 2 have no body either.

## Questions for the team (not bugs yet)

- **A.** An unknown query parameter (`?colour=red`) is ignored. The test strategy says it should
  return 422. Which one do we want?
- **B.** An amend that changes nothing still sets the status to AMENDED and will write an audit
  entry. Should it be a no-op instead?
- **C.** Trade IDs are case-sensitive: `X-dup` and `X-DUP` are two different trades. Is that right
  for trade IDs?
- **D.** `date_from` after `date_to` gives an empty list. The website stops this, but should the
  API answer 422?

## Summary

- 23 things tried in 60 minutes: **7 defects** (3 major, 4 minor) and **4 questions**.
- The three major bugs have one root cause: the rules check the meaning of a value but not its
  size, while the database has limits on both. One set of new rules (length and decimals)
  fixes all three in the API, the import and the form at once.

## New automated tests to add

- A test per field at its length limit and one character over (bug 1).
- Quantity with 4 and 5 decimals, price with 6 and 7 decimals (bugs 2 and 3).
- Every error response has a JSON `detail` (bug 7).
