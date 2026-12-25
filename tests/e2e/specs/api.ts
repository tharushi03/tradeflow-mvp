import { expect, type APIRequestContext } from "@playwright/test";

/** The API the website talks to. The tests use it to create their own data. */
export const API_URL = process.env.E2E_API_URL ?? "http://localhost:8000";

export interface NewTrade {
  trade_id: string;
  side?: "BUY" | "SELL";
  instrument?: string;
  counterparty?: string;
  trader?: string;
  quantity?: string;
  price?: string;
  trade_date?: string;
}

/**
 * A prefix no other test run uses, so each run only looks at the trades it created
 * and does not depend on what an earlier run left in the database.
 */
export function uniquePrefix(): string {
  return `E2E${Date.now().toString(36).toUpperCase()}`;
}

export async function createTrade(request: APIRequestContext, trade: NewTrade): Promise<void> {
  const response = await request.post(`${API_URL}/trades`, {
    data: {
      trade_date: "2026-11-20",
      settlement_date: "2026-11-24",
      instrument: "JKH.N0000",
      side: "BUY",
      quantity: "500",
      price: "19.50",
      currency: "LKR",
      counterparty: "JOHN KEELLS STOCK BROKERS (PVT) LTD.",
      trader: "Nimal",
      ...trade,
    },
  });
  expect(response.status(), await response.text()).toBe(201);
}

/** Amend a trade: PUT sends the full trade, with the changed fields. */
export async function amendTrade(request: APIRequestContext, tradeId: string, changes: Partial<NewTrade>): Promise<void> {
  const current = await request.get(`${API_URL}/trades/${encodeURIComponent(tradeId)}`);
  expect(current.status(), await current.text()).toBe(200);
  const trade = await current.json();
  const response = await request.put(`${API_URL}/trades/${encodeURIComponent(tradeId)}`, {
    data: {
      trade_id: trade.trade_id,
      trade_date: trade.trade_date,
      settlement_date: trade.settlement_date,
      instrument: trade.instrument,
      side: trade.side,
      quantity: trade.quantity,
      price: trade.price,
      currency: trade.currency,
      counterparty: trade.counterparty,
      trader: trade.trader,
      ...changes,
    },
  });
  expect(response.status(), await response.text()).toBe(200);
}

export async function cancelTrade(request: APIRequestContext, tradeId: string): Promise<void> {
  const response = await request.post(`${API_URL}/trades/${encodeURIComponent(tradeId)}/cancel`);
  expect(response.status(), await response.text()).toBe(200);
}
