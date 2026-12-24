import { expect, test } from "@playwright/test";
import { cancelTrade, createTrade, uniquePrefix } from "./api";

/**
 * The trade list page (TMS-18), test cases TC-18-01 to TC-18-07.
 * Each test creates its own trades through the API with a unique prefix and filters on it,
 * so it never depends on another test's data.
 */
test.describe("Trade list", () => {
  test("lists a trade with every column (AC-18.1)", async ({ page, request }) => {
    const prefix = uniquePrefix();
    await createTrade(request, {
      trade_id: `${prefix}-1`,
      instrument: "COMB.N0000",
      side: "SELL",
      quantity: "1200",
      price: "208.50",
      counterparty: "NDB SECURITIES (PRIVATE) LTD.",
      trader: "Kamala",
    });

    await page.goto(`/trades?q=${prefix}`);

    const row = page.locator("tbody tr");
    await expect(row).toHaveCount(1);
    const cells = row.locator("td");
    await expect(cells.nth(0)).toHaveText(`${prefix}-1`);
    await expect(cells.nth(1)).toHaveText("2026-11-20");
    await expect(cells.nth(2)).toHaveText("COMB.N0000");
    await expect(cells.nth(3)).toHaveText("SELL");
    await expect(cells.nth(4)).toContainText("1,200");
    await expect(cells.nth(5)).toContainText("208.5");
    await expect(cells.nth(5)).toContainText("LKR");
    await expect(cells.nth(6)).toHaveText("NDB SECURITIES (PRIVATE) LTD.");
    await expect(cells.nth(7)).toHaveText("Kamala");
    await expect(cells.nth(8)).toHaveText("NEW");
  });

  test("search narrows the list, and the address keeps the filter (AC-18.2, AC-18.3)", async ({ page, request }) => {
    const prefix = uniquePrefix();
    await createTrade(request, { trade_id: `${prefix}-A`, trader: "Ruwan" });
    await createTrade(request, { trade_id: `${prefix}-B`, trader: "Ayesha" });

    await page.goto("/trades");
    await page.getByLabel("Search").fill(`${prefix}-A`);

    await expect(page).toHaveURL(new RegExp(`q=${prefix}-A`));
    await expect(page.locator("tbody tr")).toHaveCount(1);
    await expect(page.locator("tbody tr td").first()).toHaveText(`${prefix}-A`);

    // Opening the same address again (sharing the link) shows the same result.
    await page.reload();
    await expect(page.getByLabel("Search")).toHaveValue(`${prefix}-A`);
    await expect(page.locator("tbody tr")).toHaveCount(1);
  });

  test("side and status filters show only matching trades (AC-18.2)", async ({ page, request }) => {
    const prefix = uniquePrefix();
    await createTrade(request, { trade_id: `${prefix}-BUY`, side: "BUY" });
    await createTrade(request, { trade_id: `${prefix}-SELL`, side: "SELL" });
    await createTrade(request, { trade_id: `${prefix}-GONE`, side: "SELL" });
    await cancelTrade(request, `${prefix}-GONE`);

    await page.goto(`/trades?q=${prefix}`);
    await expect(page.locator("tbody tr")).toHaveCount(3);

    await page.getByLabel("Side").selectOption("SELL");
    await expect(page).toHaveURL(/side=SELL/);
    await expect(page.locator("tbody tr")).toHaveCount(2);

    await page.getByLabel("Status").selectOption("CANCELLED");
    await expect(page.locator("tbody tr")).toHaveCount(1);
    await expect(page.locator("tbody tr td").first()).toHaveText(`${prefix}-GONE`);
    await expect(page.locator("tbody tr td").last()).toHaveText("CANCELLED");
  });

  test("changing a filter goes back to page 1 (AC-18.2)", async ({ page, request }) => {
    const prefix = uniquePrefix();
    for (let i = 1; i <= 12; i++) {
      await createTrade(request, { trade_id: `${prefix}-${String(i).padStart(2, "0")}` });
    }

    await page.goto(`/trades?q=${prefix}&page_size=10&page=2`);
    await expect(page.getByText("Page 2 of 2")).toBeVisible();
    await expect(page.locator("tbody tr")).toHaveCount(2);
    await expect(page.getByRole("button", { name: "Next →" })).toBeDisabled();

    await page.getByLabel("Side").selectOption("BUY");
    await expect(page.getByText("Page 1 of 2")).toBeVisible();
    await expect(page).not.toHaveURL(/page=2/);
  });

  test("says so when no trade matches (AC-18.4)", async ({ page }) => {
    await page.goto(`/trades?q=${uniquePrefix()}-nothing`);

    await expect(page.getByText("No trades match these filters.")).toBeVisible();
    await expect(page.locator("table")).toHaveCount(0);
  });
});
