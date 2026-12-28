import { expect, test, type Page } from "@playwright/test";
import { amendTrade, cancelTrade, createTrade, uniquePrefix } from "./api";

/**
 * Create, amend and cancel a trade, and check what the website shows (TMS-33).
 *
 * The form (TMS-23) and the cancel button (TMS-29) are not built yet, so these tests make the
 * change through the API, as the form will, and check the result in the real trade list.
 * When the screens land, the "through the screen" tests at the bottom replace the API step.
 */
test.describe("Trade lifecycle", () => {
  test("a created trade appears in the list as NEW and survives a reload", async ({ page, request }) => {
    const id = `${uniquePrefix()}-NEW`;
    await createTrade(request, { trade_id: id, quantity: "500" });

    await openTrade(page, id);
    await expect(cell(page, 8)).toHaveText("NEW");

    await page.reload();
    await expect(cell(page, 0)).toHaveText(id);
  });

  test("an amended trade shows its new quantity and price, and status AMENDED", async ({ page, request }) => {
    const id = `${uniquePrefix()}-AMEND`;
    await createTrade(request, { trade_id: id, quantity: "500", price: "19.50" });

    await amendTrade(request, id, { quantity: "750", price: "20.25" });

    await openTrade(page, id);
    await expect(cell(page, 4)).toHaveText("750");
    await expect(cell(page, 5)).toContainText("20.25");
    await expect(cell(page, 8)).toHaveText("AMENDED");
  });

  test("a cancelled trade is still in the list, with status CANCELLED", async ({ page, request }) => {
    const id = `${uniquePrefix()}-CANCEL`;
    await createTrade(request, { trade_id: id });

    await cancelTrade(request, id);

    // Cancel never deletes: the trade is still listed, now as CANCELLED.
    await openTrade(page, id);
    await expect(page.locator("tbody tr")).toHaveCount(1);
    await expect(cell(page, 8)).toHaveText("CANCELLED");
  });

  test.describe("through the screen", () => {
    test.fixme("create a trade with the form (needs TMS-23)", async ({ page }) => {
      // Open /trades/new, fill every field, submit, land on the list and see the trade as NEW.
      // A field breaking a rule shows its message before submitting (AC-23.1).
      await page.goto("/trades/new");
    });

    test.fixme("edit a trade with the form (needs TMS-23)", async ({ page }) => {
      // Open a trade, change the quantity, save, see the new quantity and AMENDED in the list.
      await page.goto("/trades");
    });

    test.fixme("cancel a trade with the button, after confirming (needs TMS-29)", async ({ page }) => {
      // Click Cancel, choose No: nothing changes. Click Cancel, choose Yes: status CANCELLED (AC-29.1, 29.2).
      await page.goto("/trades");
    });
  });
});

async function openTrade(page: Page, tradeId: string): Promise<void> {
  await page.goto(`/trades?q=${encodeURIComponent(tradeId)}`);
  await expect(page.locator("tbody tr")).toHaveCount(1);
}

function cell(page: Page, column: number) {
  return page.locator("tbody tr").first().locator("td").nth(column);
}
