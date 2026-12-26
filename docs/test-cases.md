# Test cases

Functional, validation and boundary test cases for TradeFlow (TMS-15). Every case names the
acceptance criterion it checks ([acceptance-criteria.md](acceptance-criteria.md)), and every
criterion for the features below has at least one case (AC-15.1). The plan these cases follow
is in [test-strategy.md](test-strategy.md).

| | |
| --- | --- |
| Owner | Zeenath |
| Backlog | #15 |
| Covers | TMS-12, 13, 14, 16, 17, 18, 19 in full; TMS-20, 22, 23, 28, 29 as drafts until they are built |

## How to read this file

**ID.** `TC-<task>-<number>`, for example `TC-12-03` is the third case for TMS-12.

**Type.**

- **Functional:** the feature does its job with good input.
- **Validation:** bad input is rejected with the right reason key ([ADR-003](adr/003-stable-reject-reason-codes.md)) and nothing is saved.
- **Boundary:** a value right at the edge of a rule: just below, on, and just above it.

**Automated.** The C# test that runs the case (`Class.Method` in `server/tests/TradeFlow.Tests`),
`Manual` when a person runs it, or `Not yet` when the feature or its test does not exist.
A case marked `Not yet` is a gap and is listed in the summary at the end.

**Techniques used.**

- **Equivalence partitioning:** inputs that behave the same are one group, and one value per
  group is tested. For `quantity`: positive number / zero / negative / not a number / empty.
- **Boundary value analysis:** each limit is tested just below, on and just above it. For
  `trade_date`: yesterday / today / tomorrow.

**Test data.** `sample-data/trades_valid_20.csv`, `trades_valid_20.json`, `trades_valid_1k.csv`
and `trades_invalid.csv` (one bad row per rule; its `reason` column says which). The sample data
uses a fixed "today" of `2026-12-01`; the API uses the real date.

A valid trade used as the base for most API cases (each case changes one field):

```json
{"trade_id": "T1001", "trade_date": "2026-11-20", "settlement_date": "2026-11-24",
 "instrument": "JKH.N0000", "side": "BUY", "quantity": "500", "price": "195.50",
 "currency": "LKR", "counterparty": "ABC Securities", "trader": "Nimal"}
```

## 1. Validation rules (shared by the API and the import)

The same rules run for `POST /trades`, `PUT /trades/{id}` and every imported row
([ADR-002](adr/002-shared-validation-rules.md)). These cases check each rule once, at the rule
level; sections 2 and 5 check that the API and the import use them.

### 1.1 One case per reject reason

| ID | Type | Traces to | Input (one field changed) | Expected | Automated |
| --- | --- | --- | --- | --- | --- |
| TC-17-01 | Validation | AC-17.1 | `trade_id` empty | `missing_trade_id` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-02 | Validation | AC-17.1 | `trade_id` only spaces | `missing_trade_id` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-03 | Validation | AC-17.1 | `trade_date` empty | `invalid_trade_date` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-04 | Validation | AC-17.1 | `trade_date` `20/11/2026` (wrong format) | `invalid_trade_date` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-05 | Validation | AC-17.1 | `settlement_date` `soon` | `invalid_settlement_date` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-06 | Validation | AC-17.1 | `instrument` empty | `missing_instrument` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-07 | Validation | AC-17.1 | `side` `HOLD` | `invalid_side` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-08 | Validation | AC-17.1 | `quantity` `abc` | `non_positive_quantity` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-09 | Validation | AC-17.1 | `price` `Infinity` | `non_positive_price` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-10 | Validation | AC-17.1 | `currency` `RUPEES` | `invalid_currency` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-11 | Validation | AC-17.1 | `counterparty` empty | `missing_counterparty` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-12 | Validation | AC-17.1 | `trader` missing (null) | `missing_trader` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-13 | Validation | AC-17.4 | `side` `HOLD`, `quantity` `0`, `currency` `lkr` | all three reasons, in field order | `TradeRulesTests.AllBrokenRulesAreReportedInFieldOrder` |
| TC-17-14 | Functional | AC-17.1 | the valid base trade | no reasons | `TradeRulesTests.GoodTradePasses` |
| TC-17-15 | Functional | AC-17.1 | every row of `trades_valid_20.csv` and `trades_valid_1k.csv` | no reasons | `TradeRulesTests.ValidSampleFilesPassEveryRule` |
| TC-17-16 | Functional | AC-17.1 | every row of `trades_invalid.csv` | exactly the reason in its `reason` column | `TradeRulesTests.InvalidSampleFileGetsExactlyTheExpectedReason` |

### 1.2 Boundaries

| ID | Type | Traces to | Input | Expected | Automated |
| --- | --- | --- | --- | --- | --- |
| TC-17-20 | Boundary | AC-17.1 | `quantity` `-100` | `non_positive_quantity` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-21 | Boundary | AC-17.1 | `quantity` `0` | `non_positive_quantity` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-22 | Boundary | AC-17.1 | `quantity` `0.0001` (smallest positive we test) | valid | `TradeRulesTests.BoundariesThatAreValid` |
| TC-17-23 | Boundary | AC-17.1 | `quantity` `1e3` (scientific notation) | valid, 1000 | `TradeRulesTests.BoundariesThatAreValid` |
| TC-17-24 | Boundary | AC-17.1 | `quantity` `NaN` | `non_positive_quantity` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-25 | Boundary | AC-17.1 | `price` `-5.25` | `non_positive_price` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-26 | Boundary | AC-17.1 | `price` `0` | `non_positive_price` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-27 | Boundary | AC-17.1 | `price` ` 195.50 ` (spaces around) | valid, 195.50 | `TradeRulesTests.BoundariesThatAreValid` |
| TC-17-28 | Boundary | AC-17.1 | `trade_date` = today | valid | `TradeRulesTests.BoundariesThatAreValid` |
| TC-17-29 | Boundary | AC-17.1 | `trade_date` = tomorrow | `invalid_trade_date` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-30 | Boundary | AC-17.1 | `trade_date` `2026-02-30` (no such day) | `invalid_trade_date` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-31 | Boundary | AC-17.1 | `settlement_date` one day before `trade_date` | `invalid_settlement_date` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-32 | Boundary | AC-17.1 | `settlement_date` = `trade_date` | valid | `TradeRulesTests.BoundariesThatAreValid` |
| TC-17-33 | Boundary | AC-17.1 | `settlement_date` empty or missing (it is optional) | valid | `TradeRulesTests.BoundariesThatAreValid` |
| TC-17-34 | Boundary | AC-17.1 | `currency` `LK` (2 letters) | `invalid_currency` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-35 | Boundary | AC-17.1 | `currency` `lkr` (lowercase) | `invalid_currency` | `TradeRulesTests.EachRuleReportsItsReason` |
| TC-17-36 | Boundary | AC-17.1 | `currency` `LKRS` (4 letters) | `invalid_currency` | Not yet |
| TC-17-37 | Boundary | AC-17.1 | `side` `buy` (lowercase) | `invalid_side` | `TradeRulesTests.EachRuleReportsItsReason` |

### 1.3 Duplicates

| ID | Type | Traces to | Input | Expected | Automated |
| --- | --- | --- | --- | --- | --- |
| TC-17-40 | Validation | AC-17.2 | same `trade_id` twice in one file | first kept, second `duplicate_trade_id` | `TradeRulesTests.DuplicatesKeepTheFirstCopy`, `ImportValidatorTests.DuplicateKeepsTheFirstCopy` |
| TC-17-41 | Validation | AC-17.3 | a row whose `trade_id` is already in the database | `duplicate_trade_id` | `TradeRulesTests.DuplicatesAgainstExistingDatabaseIds`, `ImportValidatorTests.IdsAlreadyInTheDatabaseAreDuplicates` |
| TC-17-42 | Boundary | AC-17.2 | two rows with a blank `trade_id` | both `missing_trade_id`, not `duplicate_trade_id` | `TradeRulesTests.BlankIdsAreNotCountedAsDuplicates` |
| TC-17-43 | Functional | AC-17.1 | `trades_invalid.csv` through the import validator | 5 valid, 14 rejected, each with its expected reason | `ImportValidatorTests.InvalidSampleFileSplitsFiveValidAndFourteenRejected`, `ImportValidatorTests.EveryRejectedRowHasTheExpectedReason` |
| TC-17-44 | Validation | AC-17.4 | an imported row breaking several rules | every reason listed, in field order | `ImportValidatorTests.ARowBreakingSeveralRulesListsThemAll` |

## 2. Trade API

### 2.1 Create a trade, `POST /trades` (TMS-12)

| ID | Type | Traces to | Precondition | Steps / input | Expected | Automated |
| --- | --- | --- | --- | --- | --- | --- |
| TC-12-01 | Functional | AC-12.1 | empty database | POST the valid base trade | 201, the saved trade, status `NEW` | `CreateTradeApiTests.CreateReturns201AndTheSavedTrade` |
| TC-12-02 | Functional | AC-12.1 | empty database | POST without `settlement_date` | 201, `settlement_date` null | `CreateTradeApiTests.SettlementDateIsOptional` |
| TC-12-03 | Functional | AC-12.1 | empty database | POST `price` `195.500000` | 201, price returned as `195.5` (exact, no padding zeros) | `CreateTradeApiTests.ExactDecimalsAreKept` |
| TC-12-04 | Functional | AC-12.1 | empty database | POST text fields with spaces around | 201, values saved trimmed | `CreateTradeApiTests.TextIsTrimmed` |
| TC-12-05 | Validation | AC-12.2 | empty database | POST `price` `0` | 422, error on `price` of type `non_positive_price`; nothing saved | `CreateTradeApiTests.ABrokenTradeIsNotSaved` |
| TC-12-06 | Validation | AC-12.2 | — | POST with each rule broken in turn | 422 with that rule's reason key on that field | `CreateTradeValidationTests.EveryRuleReturnsItsReasonKey` |
| TC-12-07 | Validation | AC-12.3 | — | POST breaking several rules | 422, one error per broken field | `CreateTradeValidationTests.EachBrokenFieldGetsItsOwnError` |
| TC-12-08 | Validation | AC-12.3 | — | POST `{}` (all fields missing) | 422, an error for every required field | `CreateTradeValidationTests.MissingFieldsAreReported` |
| TC-12-09 | Boundary | AC-12.2 | — | POST `trade_date` = tomorrow | 422, `invalid_trade_date` | `CreateTradeValidationTests.FutureTradeDateIsRejected` |
| TC-12-10 | Validation | AC-12.3 | — | POST broken JSON, a JSON list instead of an object, or a field sent as a list | 422 with a clear error, nothing saved | `CreateTradeValidationTests.BrokenJsonIsRejected`, `.BodyMustBeAJsonObject`, `.AFieldMustBeASingleValue` |
| TC-12-11 | Validation | AC-12.4 | `T1001` exists | POST another `T1001` | 422, `duplicate_trade_id` on `trade_id` | `CreateTradeApiTests.DuplicateTradeIdIsRejected` |
| TC-12-12 | Functional | AC-12.5 | empty database | POST with `"status": "CANCELLED"` | 201, status `NEW` | `CreateTradeApiTests.StatusFromTheClientIsIgnored` |

### 2.2 List trades, `GET /trades` (TMS-13)

The endpoint is not built yet. These cases define what it must do; the parameter names come
from `frontend/lib/api.ts`. Page size 100 as the maximum is the proposed limit.

| ID | Type | Traces to | Precondition | Steps / input | Expected | Automated |
| --- | --- | --- | --- | --- | --- | --- |
| TC-13-01 | Functional | AC-13.1 | 1,000 trades (`trades_valid_1k.csv`) | GET `/trades` | 200, 25 items, newest `trade_date` first, `total` 1000, `pages` 40 | Not yet |
| TC-13-02 | Functional | AC-13.1 | 3 trades with the same `trade_date` | GET `/trades` twice | the same order both times | Not yet |
| TC-13-03 | Functional | AC-13.2 | trades in Nov and Dec | GET `?date_from=2026-12-01` | only trades on or after 1 Dec; `total` matches | Not yet |
| TC-13-04 | Functional | AC-13.2 | trades in Nov and Dec | GET `?date_to=2026-11-30` | only trades on or before 30 Nov | Not yet |
| TC-13-05 | Boundary | AC-13.2 | a trade dated `2026-12-01` | GET `?date_from=2026-12-01&date_to=2026-12-01` | that trade is included (both ends inclusive) | Not yet |
| TC-13-06 | Functional | AC-13.2 | several instruments | GET `?instrument=JKH.N0000` | only that instrument | Not yet |
| TC-13-07 | Functional | AC-13.2 | BUY and SELL trades | GET `?side=SELL` | only SELL | Not yet |
| TC-13-08 | Functional | AC-13.2 | one cancelled trade | GET `?status=CANCELLED` | only that trade | Not yet |
| TC-13-09 | Functional | AC-13.2 | mixed trades | GET `?side=BUY&status=NEW` | only trades matching both | Not yet |
| TC-13-10 | Functional | AC-13.3 | trader `Nimal`, counterparty `ABC Securities` | GET `?q=nimal`, `?q=abc`, `?q=T100`, `?q=JKH` | matches by trader, counterparty, trade ID, instrument; case ignored | Not yet |
| TC-13-11 | Functional | AC-13.2 | any trades | GET `?q=zzzz` | 200, `items` empty, `total` 0, `pages` 0 | Not yet |
| TC-13-12 | Functional | AC-13.4 | 30 trades | GET `?page=2&page_size=10` | trades 11–20 | Not yet |
| TC-13-13 | Boundary | AC-13.4 | 30 trades | GET `?page=3&page_size=10`, then `?page=4&page_size=10` | page 3 has 10 items; page 4 is empty, `total` still 30 | Not yet |
| TC-13-14 | Boundary | AC-13.4 | 30 trades | GET `?page_size=1`, `?page_size=100` | 1 item; 30 items | Not yet |
| TC-13-15 | Validation | AC-13.4 | — | GET `?page=0`, `?page_size=0`, `?page_size=101` | 422 | Not yet |
| TC-13-16 | Validation | AC-13.2 | — | GET `?date_from=2026-13-45`, `?side=HOLD`, `?status=DELETED` | 422 naming the parameter | Not yet |

### 2.3 Get, amend and cancel a trade (TMS-16)

| ID | Type | Traces to | Precondition | Steps / input | Expected | Automated |
| --- | --- | --- | --- | --- | --- | --- |
| TC-16-01 | Functional | AC-16.1 | `T1001` exists | GET `/trades/T1001` | 200, the trade | `TradeLifecycleApiTests.GetATrade` |
| TC-16-02 | Validation | AC-16.1 | — | GET `/trades/NOPE` | 404, the message names `NOPE` | `TradeLifecycleApiTests.GetUnknownTradeIs404` |
| TC-16-03 | Functional | AC-16.2 | `T1001` exists | PUT with a new quantity and price | 200, values saved, status `AMENDED`, `updated_at` later | `TradeLifecycleApiTests.AmendChangesFieldsAndSetsStatusAmended` |
| TC-16-04 | Validation | AC-16.2 | `T1001` exists | PUT with `price` `0` | 422 `non_positive_price`; the stored trade is unchanged | `TradeLifecycleApiTests.AmendUsesTheSameRulesAndChangesNothingWhenRejected`, `AmendCancelValidationTests.AmendUsesTheSameRulesAsCreate` |
| TC-16-05 | Validation | AC-16.2 | `T1001` exists | PUT with `trade_id` `T9999` | 422, the trade ID cannot change | `TradeLifecycleApiTests.TradeIdCannotBeChanged` |
| TC-16-06 | Validation | AC-16.2 | — | PUT `/trades/NOPE` | 404 | `TradeLifecycleApiTests.AmendUnknownTradeIs404` |
| TC-16-07 | Validation | AC-16.2 | `T1001` exists | PUT with a JSON list as the body | 422 | `AmendCancelValidationTests.AmendBodyMustBeAJsonObject` |
| TC-16-08 | Functional | AC-16.3 | `T1001` exists | POST `/trades/T1001/cancel` | 200, status `CANCELLED`, GET still finds it | `TradeLifecycleApiTests.CancelSetsStatusAndKeepsTheTrade` |
| TC-16-09 | Boundary | AC-16.3 | `T1001` cancelled | cancel it again | 200, still `CANCELLED`, nothing else changes | `TradeLifecycleApiTests.CancelTwiceIsHarmless` |
| TC-16-10 | Validation | AC-16.3 | — | POST `/trades/NOPE/cancel` | 404 | `TradeLifecycleApiTests.CancelUnknownTradeIs404` |
| TC-16-11 | Validation | AC-16.4 | `T1001` cancelled | PUT new values | 409, the trade is unchanged | `TradeLifecycleApiTests.CancelledTradeCannotBeAmended` |
| TC-16-12 | Validation | AC-16.4 | `T1001` exists | DELETE `/trades/T1001` | 405, the trade still exists | `TradeLifecycleApiTests.ThereIsNoDelete`, `AmendCancelValidationTests.ThereIsNoDelete` |

## 3. Reading trade files (TMS-14)

| ID | Type | Traces to | Input | Expected | Automated |
| --- | --- | --- | --- | --- | --- |
| TC-14-01 | Functional | AC-14.1 | `trades_valid_20.csv` | 20 rows, CSV | `TradeFileReaderTests.SampleCsvLoads` |
| TC-14-02 | Functional | AC-14.1 | `trades_valid_20.json` | 20 rows with the same values as the CSV | `TradeFileReaderTests.SampleJsonLoadsAndMatchesCsv` |
| TC-14-03 | Functional | AC-14.1 | `trades_valid_1k.csv` | 1,000 rows | `TradeFileReaderTests.ThousandRowFileLoads` |
| TC-14-04 | Functional | AC-14.2 | header in another letter case, with spaces, with an Excel BOM | loads correctly | `TradeFileReaderTests.HeaderCaseSpacesAndExcelBomAreHandled` |
| TC-14-05 | Functional | AC-14.2 | columns in a different order, extra columns, no `status` column | loads; extra columns ignored | `TradeFileReaderTests.StatusIsOptionalAndExtraColumnsAreIgnored` |
| TC-14-06 | Functional | AC-14.2 | quoted values with commas, blank lines | loads correctly | `TradeFileReaderTests.QuotedCommasAndBlankLines` |
| TC-14-07 | Functional | AC-14.2 | Windows line endings | loads correctly | `TradeFileReaderTests.WindowsLineEndingsWork` |
| TC-14-08 | Functional | AC-14.2 | JSON numbers like `195.50`, `null` values | digits kept exactly; `null` read as blank | `TradeFileReaderTests.JsonKeepsNumberDigitsAndTurnsNullIntoBlank` |
| TC-14-09 | Functional | AC-14.2 | rows with bad values | passed through for validation, not rejected by the reader | `TradeFileReaderTests.InvalidRowsArePassedThroughNotRejected` |
| TC-14-10 | Validation | AC-14.3 | empty file, or only blank lines | "File is empty" | `TradeFileReaderTests.BrokenFilesGiveClearErrors` |
| TC-14-11 | Validation | AC-14.3 | `trades.xlsx`, or a file with no extension | "Unsupported file type (...)" | `TradeFileReaderTests.BrokenFilesGiveClearErrors` |
| TC-14-12 | Boundary | AC-14.3 | header only (CSV) or `[]` (JSON) | "no trade rows" | `TradeFileReaderTests.BrokenFilesGiveClearErrors` |
| TC-14-13 | Validation | AC-14.3 | CSV without a `trader` column | "Missing column: trader" | `TradeFileReaderTests.BrokenFilesGiveClearErrors` |
| TC-14-14 | Validation | AC-14.3 | a column twice in the header; a line with too many or too few values; an unclosed quote | a message naming the problem and the line | `TradeFileReaderTests.BrokenFilesGiveClearErrors` |
| TC-14-15 | Validation | AC-14.3 | broken JSON; JSON object instead of a list; a list item that is not an object | a message naming the problem | `TradeFileReaderTests.BrokenFilesGiveClearErrors` |
| TC-14-16 | Validation | AC-14.3 | JSON trade missing a key | reported as a row problem | `TradeFileReaderTests.JsonTradeMissingAKeyIsARowProblem` |
| TC-14-17 | Validation | AC-14.3 | file that is not UTF-8 | rejected with a clear message | `TradeFileReaderTests.NonUtf8FileIsRejected` |
| TC-14-18 | Boundary | AC-14.3 | file just over the 50 MB limit | rejected as too large | `TradeFileReaderTests.FileTooLarge` |
| TC-14-19 | Boundary | AC-14.3 | file of exactly 50 MB | read (the limit is inclusive) | Not yet |

## 4. Trade list page (TMS-18)

Run against the full stack (`docker compose up`) at `http://localhost:3000/trades`. These need
`GET /trades` (TMS-13), so they can run only after it is merged. They become Playwright tests
in TMS-33.

| ID | Type | Traces to | Precondition | Steps | Expected | Automated |
| --- | --- | --- | --- | --- | --- | --- |
| TC-18-01 | Functional | AC-18.1 | 20 trades loaded | open `/trades` | table shows trade ID, date, instrument, side, quantity, price, counterparty, trader, status | `trade-list.spec.ts` › lists a trade with every column |
| TC-18-02 | Functional | AC-18.2 | on page 2 | change the side filter to SELL | only SELL trades; back to page 1 | `trade-list.spec.ts` › changing a filter goes back to page 1 |
| TC-18-03 | Functional | AC-18.2 | 20 trades | type a trader's name in search | only that trader's trades | `trade-list.spec.ts` › search narrows the list |
| TC-18-04 | Functional | AC-18.3 | filters set | copy the address, open it in a new tab | the same filters and results | `trade-list.spec.ts` › search narrows the list (reload) |
| TC-18-05 | Functional | AC-18.4 | trades loaded | search for `zzzz` | a "no trades match" message, not an empty table | `trade-list.spec.ts` › says so when no trade matches |
| TC-18-06 | Validation | AC-18.4 | API stopped (`docker stop tradeflow-api`) | open `/trades` | a message that trades could not be loaded | Manual |
| TC-18-07 | Boundary | AC-18.2 | 26 trades | go to the last page | 1 trade; the "next" button is disabled | `trade-list.spec.ts` › changing a filter goes back to page 1 (next disabled on the last page) |

## 5. Saving an import, and features not built yet

TMS-19 (saving an import) is built and its cases are automated. The other cases are drafts, so
every criterion has a case; they are reviewed again when the feature is built.

| ID | Type | Traces to | Steps / input | Expected | Automated |
| --- | --- | --- | --- | --- | --- |
| TC-19-01 | Functional | AC-19.1 | import `trades_invalid.csv` | 5 rows in `trades` (status `NEW`), 14 in `rejected_rows` with their reasons, one `import_runs` row with 5 / 14 | `ImportServiceTests.SampleFileSavesValidRowsRejectedRowsAndASummary`, `.RejectedRowsKeepTheirRowNumberReasonAndOriginalValues` |
| TC-19-02 | Functional | AC-19.2 | look up a trade created by that import | it records the import run that created it | `ImportServiceTests.EachImportedTradeRecordsTheImportThatCreatedIt` |
| TC-19-03 | Validation | AC-19.3 | make the database fail halfway through an import (a 40-character instrument passes the rules but not the 32-character column) | no rows from the file saved; the run is `FAILED` | `ImportServiceTests.WhenSavingFailsNothingFromTheFileIsKeptAndTheRunIsFailed` |
| TC-20-01 | Functional | AC-20.1 | create, amend, then cancel `T1001` | three audit entries with who, when, action, before and after | Not yet |
| TC-20-02 | Functional | AC-20.2 | amend only the price | the audit entry shows old and new price | Not yet |
| TC-22-01 | Functional | AC-22.1 | upload `trades_invalid.csv` | total 19, accepted 5, rejected 14, with reasons | Not yet |
| TC-22-02 | Validation | AC-22.2 | upload a `.xlsx` file | 422 with the file error; nothing saved | Not yet |
| TC-22-03 | Functional | AC-22.3 | import 3 files, then GET `/imports` | 3 runs, newest first, with who, when and counts | Not yet |
| TC-23-01 | Validation | AC-23.1 | in the form, enter quantity `0` | message next to quantity before submitting | Not yet |
| TC-23-02 | Functional | AC-23.2 | submit a valid form | trade saved and shown in the list | Not yet |
| TC-23-03 | Validation | AC-23.3 | submit a duplicate trade ID | the API's error shown next to trade ID | Not yet |
| TC-28-01 | Functional | AC-28.1 | upload `trades_invalid.csv` on the import page | counts and a table of rejected rows with row number, trade ID, reason | Not yet |
| TC-28-02 | Functional | AC-28.2 | click "Download template" | a CSV with the correct header and one example row | Not yet |
| TC-28-03 | Validation | AC-28.3 | upload broken JSON | the file error shown; nothing imported | Not yet |
| TC-29-01 | Functional | AC-29.1 | click Cancel, then No | nothing changes | Not yet |
| TC-29-02 | Functional | AC-29.2 | click Cancel, then Yes | the trade shows `CANCELLED` in the list | Not yet |

## 6. Traceability

Every acceptance criterion for the features in this file, and the cases that check it.

| AC | Test cases | Automated |
| --- | --- | --- |
| AC-12.1 | TC-12-01 to TC-12-04 | Yes |
| AC-12.2 | TC-12-05, TC-12-06, TC-12-09 | Yes |
| AC-12.3 | TC-12-07, TC-12-08, TC-12-10 | Yes |
| AC-12.4 | TC-12-11 | Yes |
| AC-12.5 | TC-12-12 | Yes |
| AC-13.1 | TC-13-01, TC-13-02 | Not yet (TMS-13) |
| AC-13.2 | TC-13-03 to TC-13-09, TC-13-11, TC-13-16 | Not yet (TMS-13) |
| AC-13.3 | TC-13-10 | Not yet (TMS-13) |
| AC-13.4 | TC-13-12 to TC-13-15 | Not yet (TMS-13) |
| AC-14.1 | TC-14-01 to TC-14-03 | Yes |
| AC-14.2 | TC-14-04 to TC-14-09 | Yes |
| AC-14.3 | TC-14-10 to TC-14-19 | Yes, except TC-14-19 |
| AC-16.1 | TC-16-01, TC-16-02 | Yes |
| AC-16.2 | TC-16-03 to TC-16-07 | Yes |
| AC-16.3 | TC-16-08 to TC-16-10 | Yes |
| AC-16.4 | TC-16-11, TC-16-12 | Yes |
| AC-17.1 | TC-17-01 to TC-17-16, TC-17-20 to TC-17-37, TC-17-43 | Yes, except TC-17-36 |
| AC-17.2 | TC-17-40, TC-17-42 | Yes |
| AC-17.3 | TC-17-41 | Yes |
| AC-17.4 | TC-17-13, TC-17-44 | Yes |
| AC-18.1 | TC-18-01 | Yes (Playwright) |
| AC-18.2 | TC-18-02, TC-18-03, TC-18-07 | Yes (Playwright) |
| AC-18.3 | TC-18-04 | Yes (Playwright) |
| AC-18.4 | TC-18-05, TC-18-06 | TC-18-05 yes (Playwright); TC-18-06 manual (needs the API stopped) |
| AC-19.1 – 19.3 | TC-19-01 to TC-19-03 | Yes |
| AC-20.1 – 20.2 | TC-20-01, TC-20-02 | Not yet (TMS-20) |
| AC-22.1 – 22.3 | TC-22-01 to TC-22-03 | Not yet (TMS-22) |
| AC-23.1 – 23.3 | TC-23-01 to TC-23-03 | Not yet (TMS-23) |
| AC-28.1 – 28.3 | TC-28-01 to TC-28-03 | Not yet (TMS-28) |
| AC-29.1 – 29.2 | TC-29-01, TC-29-02 | Not yet (TMS-29) |

Not covered here: the setup, CI, data quality, monitoring and process criteria (those of
TMS-01 to 11, 21, 24 to 27, and 30 onwards). They are checked by a review or by the pipeline
itself, not by a test case. The analytics stories (section 8 of the acceptance criteria) are
still proposals and get cases once they are accepted.

## 7. Gaps

Cases with no automated test yet, so the team can see what is missing:

- **TMS-13 list trades** (TC-13-01 to 16): the endpoint does not exist yet. Its xUnit tests
  come with it.
- **TC-17-36** `currency` `LKRS` and **TC-14-19** a file of exactly 50 MB: add these to the
  existing tests.
- **TC-18-06** (the API is down): manual, because the test would have to stop the API.
- **TMS-20, 22, 23, 28, 29**: draft cases; automate them with each feature.
