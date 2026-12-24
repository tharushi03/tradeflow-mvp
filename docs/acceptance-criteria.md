# Acceptance criteria — Must stories (TMS-06)

Every Must issue has criteria in **Given / When / Then** form. A story is done only when
QA has checked each of its criteria. Each criterion has an ID (`AC-12.2`) so test cases
(#15) and test reports (#41) can point back to it.

Shared definitions used below:

- **The 10 rules** and their **reason keys** are the ones in `server/src/TradeFlow.Core/Validation` (ADR-002, ADR-003):
  `missing_trade_id`, `duplicate_trade_id`, `invalid_trade_date`, `invalid_settlement_date`,
  `missing_instrument`, `invalid_side`, `non_positive_quantity`, `non_positive_price`,
  `invalid_currency`, `missing_counterparty`, `missing_trader`.
- **Active trades** = trades whose status is `NEW` or `AMENDED`. Cancelled trades are kept
  but never counted in any total, chart or figure.
- **Money is never mixed across currencies.** Every total is per currency.
- **Sample files** are the ones in `sample-data/` (#9).

---

## 1. Setup

**TMS-01 Kickoff meeting**
- AC-01.1 Given the kickoff, when it ends, then scope, roles, stack and sprint dates are written in the README and every member has agreed to them.

**TMS-02 Repo, protected main, team invited**
- AC-02.1 Given any team member, when they push a branch, then the push succeeds.
- AC-02.2 Given any team member, when they push directly to `main`, then GitHub rejects it.

**TMS-03 Board, labels, templates**
- AC-03.1 Given the project board, when opened, then it has the agreed columns and every backlog item is on it.
- AC-03.2 Given someone opens a new issue, when they pick a template, then Bug and Feature templates are offered and pre-fill their sections.

**TMS-04 README and folder skeleton**
- AC-04.1 Given `main`, when the repo is opened, then the README explains the project and every top-level folder exists with its own README.

**TMS-21 Sprint 1 review**
- AC-21.1 Given the review, when it ends, then finished Sprint 1 work has been demoed and Sprint 2 tasks have owners and dates.

## 2. DevOps and CI/CD

**TMS-07 Docker Compose**
- AC-07.1 Given a fresh clone with `.env` copied from `.env.example`, when `docker compose up --build` runs, then the database, API and website all start.
- AC-07.2 Given the stack is up, when `GET /health` is called, then it returns 200 with `"db": "ok"`.
- AC-07.3 Given the database is stopped, when `GET /health` is called, then it returns 503.

**TMS-10 CI: lint and unit tests**
- AC-10.1 Given any pull request to `main`, when it is opened or updated, then the `backend` and `frontend` checks run automatically.
- AC-10.2 Given a PR with a failing test or a lint error, when the checks finish, then the check is red and the Merge button is blocked.

**TMS-32 CI: more gates and coverage**
- AC-32.1 Given a PR, when checks run, then API tests, data-quality checks and E2E tests also run, and coverage below 70% fails the check.
- AC-32.2 Given any of these checks fails, when someone tries to merge, then the merge is blocked.

**TMS-35 Docker images and staging deploy**
- AC-35.1 Given a PR is merged to `main`, when the deploy workflow finishes, then the staging URL serves the new version.
- AC-35.2 Given a test job failed on `main`, when the deploy workflow runs, then nothing is deployed.

**TMS-36 Prometheus and Grafana**
- AC-36.1 Given the stack is running, when the Grafana dashboard is opened, then it shows request rate, error rate, response time, and rows accepted/rejected per import.
- AC-36.2 Given a file is imported, when the dashboard refreshes, then the accepted and rejected counts go up by the right amounts.

**TMS-42 Demo script and seeded data**
- AC-42.1 Given staging, when the demo script is followed from start to end, then every step works with the seeded data, and a full dry run has been done.

## 3. Data

**TMS-08 Database schema and migration**
- AC-08.1 Given an empty database, when `dotnet ef database update` runs, then the tables `trades`, `import_runs`, `rejected_rows` and `audit_log` exist.
- AC-08.2 Given the migrated database, when `dotnet ef database update 0` runs, then all four tables are removed without errors.
- AC-08.3 Given a trade with price 0, side `HOLD`, or a duplicate `trade_id`, when it is inserted directly into `trades`, then the database refuses it.

**TMS-09 Sample data generator**
- AC-09.1 Given the generator, when it runs, then `sample-data/` has valid files of 20, 1,000 and 100,000 rows, the 20-row file also as JSON, and `trades_invalid.csv`.
- AC-09.2 Given `trades_invalid.csv`, when it is read, then it has at least one row breaking each rule, and each bad row's `reason` column names that rule.
- AC-09.3 Given the generator runs twice, when the outputs are compared, then the files are identical.

## 4. Import pipeline

**TMS-14 Parse CSV and JSON files**
- AC-14.1 Given `trades_valid_20.csv` or `trades_valid_20.json`, when it is read, then 20 rows come out with the same values from both.
- AC-14.2 Given a file with columns in a different order, in a different letter case, or with extra columns, when it is read, then it loads correctly.
- AC-14.3 Given an empty file, a `.xlsx` file, broken JSON, or a CSV missing a required column, when it is read, then nothing is imported and a clear message says what is wrong (for example "Missing column: trader").

**TMS-17 Row validation with reject reasons**
- AC-17.1 Given `trades_invalid.csv`, when it is validated, then exactly the rows with an empty `reason` are valid and every other row is rejected with the reason in its `reason` column.
- AC-17.2 Given a file where the same `trade_id` appears twice, when it is validated, then the first copy is kept and the second is rejected with `duplicate_trade_id`.
- AC-17.3 Given a row whose `trade_id` already exists in the database, when it is validated, then it is rejected with `duplicate_trade_id`.
- AC-17.4 Given a row breaking several rules, when it is validated, then every broken rule is reported, in field order.

**TMS-19 Save valid rows, rejected rows and the import summary**
- AC-19.1 Given a file with 5 valid and 14 invalid rows, when it is imported, then 5 rows are added to `trades` with status `NEW`, 14 rows to `rejected_rows`, and one row to `import_runs` with accepted 5 and rejected 14.
- AC-19.2 Given an imported trade, when it is looked up, then it records which import created it.
- AC-19.3 Given the database fails halfway through an import, when the import ends, then no rows from that file are saved and the import run is marked `FAILED`.

## 5. Data quality

**TMS-27 Data quality suite on the trades table**
- AC-27.1 Given the `trades` table, when the suite runs, then it checks for empty required fields, duplicate trade IDs, values out of range and invalid side/status/currency.
- AC-27.2 Given a bad row inserted on purpose, when the suite runs, then the matching expectation fails.

**TMS-30 Data quality report per import**
- AC-30.1 Given an import has finished, when its import run is opened, then a data quality report (HTML or JSON) is linked from it and shows each check as passed or failed.

## 6. Trade API

**TMS-12 Create a trade (`POST /trades`)**
- AC-12.1 Given a trade with all fields valid, when it is posted, then the API returns 201 and the saved trade with status `NEW`.
- AC-12.2 Given a trade with price 0, when it is posted, then the API returns 422 with an error on `price` of type `non_positive_price`, and nothing is saved.
- AC-12.3 Given a trade breaking several rules, when it is posted, then the 422 lists one error per broken field.
- AC-12.4 Given trade `T1001` exists, when another `T1001` is posted, then the API returns 422 with `duplicate_trade_id` on `trade_id`.
- AC-12.5 Given a status in the request body, when the trade is created, then the status is still `NEW`.

**TMS-13 List trades with search, filter and paging (`GET /trades`)**
- AC-13.1 Given 1,000 trades, when the list is requested with no filters, then the first 25 come back, newest trade date first, with the total count and number of pages.
- AC-13.2 Given filters for date range, instrument, side and status, when each is applied, then only matching trades are returned and the total matches.
- AC-13.3 Given a search word, when the list is requested, then trades whose trade ID, instrument, counterparty or trader contain it are returned.
- AC-13.4 Given page 2 with page size 10, when requested, then trades 11–20 come back.

**TMS-16 Get, amend and cancel a trade**
- AC-16.1 Given trade `T1001` exists, when `GET /trades/T1001` is called, then it is returned; for an unknown ID the API returns 404.
- AC-16.2 Given trade `T1001`, when it is amended with valid values, then the changes are saved and its status becomes `AMENDED`; invalid values return 422 and change nothing.
- AC-16.3 Given trade `T1001`, when it is cancelled, then its status becomes `CANCELLED` and the trade still exists.
- AC-16.4 Given a cancelled trade, when someone tries to amend it, then the API returns 409; there is no way to delete a trade.

**TMS-20 Audit log**
- AC-20.1 Given a trade is created, amended or cancelled, when the audit log is read, then it has one entry saying who did it, when, what action, and the values before and after.
- AC-20.2 Given an amend that changes only the price, when the audit entry is read, then it shows the old and new price.

**TMS-22 Import upload and history (`POST /imports`, `GET /imports`)**
- AC-22.1 Given a valid file, when it is uploaded, then the pipeline runs and the response shows total, accepted and rejected counts and the rejected rows with reasons.
- AC-22.2 Given a broken file, when it is uploaded, then the response is 422 with the file error and nothing is saved.
- AC-22.3 Given several imports, when the history is requested, then they are listed newest first with who, when and the counts.

**TMS-31 `/metrics` endpoint**
- AC-31.1 Given the API is running, when `/metrics` is opened, then it shows request count, error count, response time and rows accepted/rejected in Prometheus format.

## 7. Screens

**TMS-18 Trade list page**
- AC-18.1 Given the API has trades, when `/trades` is opened, then they are listed with trade ID, date, instrument, side, quantity, price, counterparty, trader and status.
- AC-18.2 Given the filters, when any is changed, then the list updates to match and returns to page 1.
- AC-18.3 Given a filtered view, when its web address is shared and opened, then the same filters are applied.
- AC-18.4 Given no trades match, when the list loads, then it says so; given the API is down, then it says the trades could not be loaded.

**TMS-23 Create and edit trade form**
- AC-23.1 Given the form, when a field breaks a rule, then the message for that field appears next to it before submitting, using the same rules as the API.
- AC-23.2 Given a valid form, when it is submitted, then the trade is saved and the user sees it in the list.
- AC-23.3 Given the API returns 422, when the response arrives, then each error is shown next to its field.

**TMS-28 Import page**
- AC-28.1 Given a file is uploaded, when the import finishes, then the page shows total, accepted and rejected counts and a table of rejected rows with row number, trade ID and reason.
- AC-28.2 Given the page, when it loads, then a "Download template" button gives a CSV with the correct header and one example row, and the required columns are listed.
- AC-28.3 Given a broken file, when it is uploaded, then the file error is shown and nothing is imported.

**TMS-29 Cancel trade action**
- AC-29.1 Given a trade, when Cancel is clicked, then a confirm step appears; choosing No changes nothing.
- AC-29.2 Given the user confirms, when the cancel finishes, then the trade shows as `CANCELLED` in the list.

## 8. Analytics (new stories, proposed)

These come from the trades already recorded; no outside price data is used.
**Scope change:** the README lists "P&L calculation" as out of scope. The team must agree to
these before they are added to the backlog.

Common rules: only active trades count; trades are processed in trade-date order (then
trade ID); every figure is per instrument and in that instrument's currency.

**A1 Holdings**
- AC-A1.1 Given BUYs of 500 and 200 JKH.N0000 and a SELL of 300, when holdings are shown, then JKH.N0000 holds 400.
- AC-A1.2 Given one of those trades is cancelled, when holdings are shown, then it is left out of the figure.
- AC-A1.3 Given an instrument whose holding is 0, when holdings are shown, then it is hidden unless "Show closed positions" is ticked.

**A2 Average buy price**
- AC-A2.1 Given BUYs of 100 at 200.00 and 300 at 180.00, when the average buy price is shown, then it is 185.00 (weighted by quantity).
- AC-A2.2 Given an instrument with no BUYs, when the average is shown, then it says "No buys".

**A3 Realised profit or loss**
- AC-A3.1 Given an average buy price of 185.00 and a SELL of 100 at 200.00, when realised P&L is shown, then it is +1,500.00 in that instrument's currency.
- AC-A3.2 Given a SELL below the average buy price, when realised P&L is shown, then it is a loss, shown with a minus sign and the word "Loss".
- AC-A3.3 Given a SELL larger than the holding at that time, when P&L is calculated, then only the held quantity counts and the sell is flagged "Sold more than held".
- AC-A3.4 Given trades in LKR and USD, when the total is shown, then there is one total per currency and they are never added together.

**A4 Last traded price**
- AC-A4.1 Given several trades in an instrument, when its last traded price is shown, then it is the price of the latest active trade, with that trade's date next to it.
- AC-A4.2 Given that date is more than 3 days old, when the price is shown, then it is marked "may be out of date".

**A5 Price trend**
- AC-A5.1 Given trades in an instrument on several days, when its trend is opened, then a line chart shows the price of each day's last trade, by date.
- AC-A5.2 Given trades on fewer than 2 days, when the trend is opened, then it says there is not enough data for a trend.

**A6 Activity**
- AC-A6.1 Given a date range, when the activity view is opened, then it shows per day the number of trades and the traded value (quantity × price) per currency.
- AC-A6.2 Given the same range, when the view is opened, then it shows BUY vs SELL counts and the top 5 instruments, counterparties and traders by number of trades.
- AC-A6.3 Given the date range changes, when the view refreshes, then every figure matches the trades in the new range.

## 9. Testing, quality and delivery

**TMS-05 Test plan and strategy**
- AC-05.1 Given `docs/test-plan.md`, when it is reviewed, then it covers scope, test levels, tools, and entry/exit criteria.

**TMS-06 Acceptance criteria (this document)**
- AC-06.1 Given every Must issue, when it is opened on GitHub, then its criteria are in this document and linked from the issue.

**TMS-11 Bug template and triage**
- AC-11.1 Given someone files a bug, when they use the template, then it asks for steps, expected result, actual result, severity and environment.
- AC-11.2 Given the README, when it is read, then severity labels and the triage steps are written down.

**TMS-15 Test cases**
- AC-15.1 Given the test cases, when each is reviewed, then it names the acceptance criterion it checks, and every criterion here has at least one case.

**TMS-24 Unit tests: pipeline and validation**
- AC-24.1 Given a PR, when CI runs, then the pipeline unit tests pass and coverage is at least 70%.

**TMS-25 Unit tests: API business logic**
- AC-25.1 Given a PR, when CI runs, then the API unit tests run and pass.

**TMS-26 API test suite**
- AC-26.1 Given every endpoint, when the suite runs, then each has at least one success test and one error test.

**TMS-33 E2E tests (Playwright)**
- AC-33.1 Given CI, when the E2E suite runs, then it covers create, edit, cancel and import in a real browser.
- AC-33.2 Given a failing E2E test, when the run ends, then a trace and screenshot are saved.

**TMS-34 Performance tests (k6)**
- AC-34.1 Given the 100k-row file and the list endpoint, when the k6 tests run, then the report shows p95 response time and error rate, compared with the agreed limit.

**TMS-38 Exploratory testing**
- AC-38.1 Given an exploratory session, when it ends, then every defect found is logged with steps, severity and a screenshot.

**TMS-39 README update**
- AC-39.1 Given a new team member with only the README, when they follow it, then they can run the app and the tests.

**TMS-40 Fix critical and major defects**
- AC-40.1 Given the bug list, when Sprint 2 ends, then no critical or major bug is open, and each fixed bug was re-tested by QA.

**TMS-41 Test summary report**
- AC-41.1 Given `docs/test-report.md`, when it is read, then it covers results, coverage, performance and every defect with its final status.

**TMS-43 Final demo and submission**
- AC-43.1 Given the demo day, when the demo ends, then it was given from staging and the repo and docs were submitted.
