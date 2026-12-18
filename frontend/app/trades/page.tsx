"use client";

// Trade list page (TMS-18): search, filters (date, instrument, side, status) and paging.
// Filters live in the URL (?side=BUY&page=2), so a filtered view can be bookmarked or shared.

import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { Suspense, useCallback, useEffect, useMemo, useState } from "react";

import {
  API_URL,
  DEFAULT_FILTERS,
  SIDES,
  STATUSES,
  fromQuery,
  listTrades,
  toQuery,
  type Side,
  type Status,
  type TradeFilters,
  type TradePage,
} from "@/lib/api";

import styles from "./trades.module.css";

const PAGE_SIZES = [10, 25, 50, 100];
const SEARCH_DELAY_MS = 300;

function formatNumber(value: string): string {
  const n = Number(value);
  if (!Number.isFinite(n)) return value;
  return n.toLocaleString("en-US", { maximumFractionDigits: 6 });
}

function TradesView() {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const filters = useMemo(() => fromQuery(new URLSearchParams(searchParams.toString())), [searchParams]);

  // Text boxes update the URL after a short pause, not on every key press.
  const [qInput, setQInput] = useState(filters.q);
  const [instrumentInput, setInstrumentInput] = useState(filters.instrument);

  const [data, setData] = useState<TradePage | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  const update = useCallback(
    (changes: Partial<TradeFilters>) => {
      const next: TradeFilters = { ...filters, ...changes };
      if (!("page" in changes)) next.page = 1; // any new filter starts again at page 1
      const query = toQuery(next);
      router.replace(query ? `${pathname}?${query}` : pathname, { scroll: false });
    },
    [filters, pathname, router],
  );

  // Keep the text boxes in step when the URL changes (back button, Clear filters).
  useEffect(() => {
    setQInput(filters.q);
    setInstrumentInput(filters.instrument);
  }, [filters.q, filters.instrument]);

  useEffect(() => {
    if (qInput.trim() === filters.q && instrumentInput.trim() === filters.instrument) return;
    const timer = setTimeout(
      () => update({ q: qInput.trim(), instrument: instrumentInput.trim() }),
      SEARCH_DELAY_MS,
    );
    return () => clearTimeout(timer);
  }, [qInput, instrumentInput, filters.q, filters.instrument, update]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    listTrades(filters, controller.signal)
      .then((page) => setData(page))
      .catch((err: unknown) => {
        if (controller.signal.aborted) return;
        setError(err instanceof Error ? err.message : String(err));
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [filters]);

  const hasFilters = toQuery({ ...filters, page: 1, page_size: DEFAULT_FILTERS.page_size }) !== "";
  const first = data && data.total > 0 ? (data.page - 1) * data.page_size + 1 : 0;
  const last = data ? Math.min(data.page * data.page_size, data.total) : 0;

  return (
    <main className={styles.page}>
      <header className={styles.header}>
        <div>
          <p className={styles.eyebrow}>TradeFlow</p>
          <h1 className={styles.title}>Trades</h1>
        </div>
        <nav className={styles.actions}>
          <Link className={styles.secondary} href="/imports">
            Import file
          </Link>
          <Link className={styles.primary} href="/trades/new">
            + New trade
          </Link>
        </nav>
      </header>

      <section className={styles.filters} aria-label="Filters">
        <label className={styles.field}>
          <span>Search</span>
          <input
            type="search"
            placeholder="Trade ID, counterparty, trader…"
            value={qInput}
            onChange={(e) => setQInput(e.target.value)}
          />
        </label>
        <label className={styles.field}>
          <span>Instrument</span>
          <input
            type="text"
            placeholder="e.g. JKH.N0000"
            value={instrumentInput}
            onChange={(e) => setInstrumentInput(e.target.value)}
          />
        </label>
        <label className={styles.field}>
          <span>From</span>
          <input
            type="date"
            value={filters.date_from}
            max={filters.date_to || undefined}
            onChange={(e) => update({ date_from: e.target.value })}
          />
        </label>
        <label className={styles.field}>
          <span>To</span>
          <input
            type="date"
            value={filters.date_to}
            min={filters.date_from || undefined}
            onChange={(e) => update({ date_to: e.target.value })}
          />
        </label>
        <label className={styles.field}>
          <span>Side</span>
          <select value={filters.side} onChange={(e) => update({ side: e.target.value as Side | "" })}>
            <option value="">All</option>
            {SIDES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </label>
        <label className={styles.field}>
          <span>Status</span>
          <select
            value={filters.status}
            onChange={(e) => update({ status: e.target.value as Status | "" })}
          >
            <option value="">All</option>
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </label>
        {hasFilters && (
          <button className={styles.clear} type="button" onClick={() => router.replace(pathname)}>
            Clear filters
          </button>
        )}
      </section>

      {error ? (
        <div className={styles.message} role="alert">
          <p>
            <strong>Couldn’t load trades.</strong> {error}
          </p>
          <p>Check that the API is running at {API_URL}.</p>
        </div>
      ) : data && data.total === 0 && !loading ? (
        <div className={styles.message}>
          <p>{hasFilters ? "No trades match these filters." : "No trades yet."}</p>
        </div>
      ) : (
        <div className={styles.tableWrap} aria-busy={loading}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Trade ID</th>
                <th>Trade date</th>
                <th>Instrument</th>
                <th>Side</th>
                <th className={styles.num}>Quantity</th>
                <th className={styles.num}>Price</th>
                <th>Counterparty</th>
                <th>Trader</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {data?.items.map((t) => (
                <tr key={t.id}>
                  <td>
                    <Link href={`/trades/${encodeURIComponent(t.trade_id)}`}>{t.trade_id}</Link>
                  </td>
                  <td>{t.trade_date}</td>
                  <td>{t.instrument}</td>
                  <td className={t.side === "BUY" ? styles.buy : styles.sell}>{t.side}</td>
                  <td className={styles.num}>{formatNumber(t.quantity)}</td>
                  <td className={styles.num}>
                    {formatNumber(t.price)} {t.currency}
                  </td>
                  <td>{t.counterparty}</td>
                  <td>{t.trader}</td>
                  <td>
                    <span className={`${styles.badge} ${styles[t.status.toLowerCase()]}`}>
                      {t.status}
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          {loading && !data && <p className={styles.loading}>Loading trades…</p>}
        </div>
      )}

      {data && data.total > 0 && !error && (
        <footer className={styles.pager}>
          <p>
            Showing {first.toLocaleString()}–{last.toLocaleString()} of{" "}
            {data.total.toLocaleString()} trades
          </p>
          <div className={styles.pagerControls}>
            <label className={styles.inline}>
              Rows per page
              <select
                value={filters.page_size}
                onChange={(e) => update({ page_size: Number(e.target.value) })}
              >
                {PAGE_SIZES.map((n) => (
                  <option key={n} value={n}>
                    {n}
                  </option>
                ))}
              </select>
            </label>
            <button
              type="button"
              disabled={data.page <= 1}
              onClick={() => update({ page: data.page - 1 })}
            >
              ← Previous
            </button>
            <span>
              Page {data.page} of {Math.max(data.pages, 1)}
            </span>
            <button
              type="button"
              disabled={data.page >= data.pages}
              onClick={() => update({ page: data.page + 1 })}
            >
              Next →
            </button>
          </div>
        </footer>
      )}
    </main>
  );
}

export default function TradesPage() {
  return (
    <Suspense fallback={<p style={{ padding: "2rem" }}>Loading trades…</p>}>
      <TradesView />
    </Suspense>
  );
}
