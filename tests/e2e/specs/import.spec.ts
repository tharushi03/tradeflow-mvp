import { test } from "@playwright/test";

/**
 * Import a file through the import page (TMS-33).
 * Needs the upload endpoint (POST /imports, TMS-22) and the import page (TMS-28): until both
 * exist these tests are marked fixme, so they show in the report as "to do" instead of failing.
 */
test.describe("Import", () => {
  test.fixme("upload trades_invalid.csv and see the counts and the reject reasons (needs TMS-22, TMS-28)", async ({ page }) => {
    // Open /imports, upload sample-data/trades_invalid.csv.
    // Expect: total 19, accepted 5, rejected 14, and a rejected row with its row number,
    // trade ID and reason, e.g. non_positive_price (AC-28.1). The 5 accepted trades are in the list.
    await page.goto("/imports");
  });

  test.fixme("a broken file shows the file error and imports nothing (needs TMS-22, TMS-28)", async ({ page }) => {
    // Upload a .xlsx file: the page shows "Unsupported file type", and no trade is added (AC-28.3).
    await page.goto("/imports");
  });
});
