// TradeFlow API client and shared types.
// GET /trades is TMS-13; its query parameters and response shape are defined here
// and must match the backend.

export const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:8000";

export type Side = "BUY" | "SELL";
export type Status = "NEW" | "AMENDED" | "CANCELLED";

export const SIDES: Side[] = ["BUY", "SELL"];
export const STATUSES: Status[] = ["NEW", "AMENDED", "CANCELLED"];

export interface Trade {
  id: number;
  trade_id: string;
  trade_date: string;
  settlement_date: string | null;
  instrument: string;
  side: Side;
  quantity: string; // exact decimal, sent as a string
  price: string; // exact decimal, sent as a string
  currency: string;
  counterparty: string;
  trader: string;
  status: Status;
  created_at: string;
  updated_at: string;
}

/** Query parameters of GET /trades. Empty values are left out of the URL. */
export interface TradeFilters {
  q: string; // free-text search: trade ID, instrument, counterparty or trader
  instrument: string;
  side: Side | "";
  status: Status | "";
  date_from: string; // YYYY-MM-DD, trade_date on or after
  date_to: string; // YYYY-MM-DD, trade_date on or before
  page: number; // from 1
  page_size: number;
}

export const DEFAULT_FILTERS: TradeFilters = {
  q: "",
  instrument: "",
  side: "",
  status: "",
  date_from: "",
  date_to: "",
  page: 1,
  page_size: 25,
};

/** Response of GET /trades. */
export interface TradePage {
  items: Trade[];
  total: number;
  page: number;
  page_size: number;
  pages: number;
}

export function toQuery(filters: TradeFilters): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(filters)) {
    const isDefault = value === DEFAULT_FILTERS[key as keyof TradeFilters];
    if (value !== "" && value !== null && !isDefault) params.set(key, String(value));
  }
  return params.toString();
}

export function fromQuery(params: URLSearchParams): TradeFilters {
  const text = (key: string) => params.get(key)?.trim() ?? "";
  const positive = (key: string, fallback: number) => {
    const n = Number(params.get(key));
    return Number.isInteger(n) && n > 0 ? n : fallback;
  };
  const side = text("side").toUpperCase();
  const status = text("status").toUpperCase();
  return {
    q: text("q"),
    instrument: text("instrument"),
    side: (SIDES as string[]).includes(side) ? (side as Side) : "",
    status: (STATUSES as string[]).includes(status) ? (status as Status) : "",
    date_from: text("date_from"),
    date_to: text("date_to"),
    page: positive("page", DEFAULT_FILTERS.page),
    page_size: positive("page_size", DEFAULT_FILTERS.page_size),
  };
}

export async function listTrades(filters: TradeFilters, signal?: AbortSignal): Promise<TradePage> {
  const query = toQuery(filters);
  const response = await fetch(`${API_URL}/trades${query ? `?${query}` : ""}`, {
    signal,
    cache: "no-store",
  });
  if (!response.ok) {
    throw new Error(`The API answered ${response.status} ${response.statusText}`.trim());
  }
  return (await response.json()) as TradePage;
}
