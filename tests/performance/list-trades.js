// Performance test (TMS-34): many users paging, filtering and searching the trade list at once.
//
//   docker compose up --build -d --wait        (from the repo root)
//   k6 run tests/performance/list-trades.js
//
// Without k6 installed, run it in Docker:
//   docker run --rm -i -e BASE_URL=http://host.docker.internal:8000 grafana/k6 run - < tests/performance/list-trades.js
//
// BASE_URL        the API (default http://localhost:8000)
// SEED_TRADES     trades created before the test, so the list has data (default 1000)
// VUS, DURATION   load: virtual users and how long (default 50 users for 1 minute)

import http from "k6/http";
import { check, sleep } from "k6";

const BASE_URL = __ENV.BASE_URL || "http://localhost:8000";
const SEED_TRADES = Number(__ENV.SEED_TRADES || 1000);

const INSTRUMENTS = ["JKH.N0000", "COMB.N0000", "HNB.N0000", "SAMP.N0000", "DIAL.N0000", "LOLC.N0000"];
const COUNTERPARTIES = ["JOHN KEELLS STOCK BROKERS (PVT) LTD.", "NDB SECURITIES (PRIVATE) LTD.", "ASIA SECURITIES (PVT) LTD."];
const TRADERS = ["Nimal", "Kamala", "Ruwan", "Ayesha"];

export const options = {
  setupTimeout: "5m",
  scenarios: {
    browse: {
      executor: "constant-vus",
      vus: Number(__ENV.VUS || 50),
      duration: __ENV.DURATION || "1m",
    },
  },
  // The gate: if any threshold fails, k6 exits with an error and the CI job fails.
  thresholds: {
    http_req_failed: ["rate<0.01"], // under 1% errors: any 5xx under load is a bug
    "http_req_duration{name:list}": ["p(95)<500"], // 95% of list requests answer in under 0.5 s
    "http_req_duration{name:filter}": ["p(95)<500"],
    "http_req_duration{name:search}": ["p(95)<800"], // text search does more work
    checks: ["rate>0.99"],
  },
};

const pick = (list) => list[Math.floor(Math.random() * list.length)];

/** Create the trades the test will read. Runs once, before the virtual users start. */
export function setup() {
  const prefix = `K6${Date.now().toString(36).toUpperCase()}`;
  const batchSize = 50;
  for (let start = 0; start < SEED_TRADES; start += batchSize) {
    const requests = [];
    for (let i = start; i < Math.min(start + batchSize, SEED_TRADES); i++) {
      const day = String(1 + (i % 28)).padStart(2, "0");
      requests.push({
        method: "POST",
        url: `${BASE_URL}/trades`,
        body: JSON.stringify({
          trade_id: `${prefix}-${String(i).padStart(6, "0")}`,
          trade_date: `2026-11-${day}`,
          instrument: INSTRUMENTS[i % INSTRUMENTS.length],
          side: i % 2 === 0 ? "BUY" : "SELL",
          quantity: String(100 + (i % 900)),
          price: (19 + (i % 400) / 100).toFixed(2),
          currency: "LKR",
          counterparty: COUNTERPARTIES[i % COUNTERPARTIES.length],
          trader: TRADERS[i % TRADERS.length],
        }),
        params: { headers: { "Content-Type": "application/json" }, tags: { name: "seed" } },
      });
    }
    const responses = http.batch(requests);
    const failed = responses.filter((r) => r.status !== 201);
    if (failed.length > 0) {
      throw new Error(`Seeding failed: ${failed[0].status} ${failed[0].body}`);
    }
  }
  return { prefix };
}

/** One virtual user: what someone looking at the trade list does, again and again. */
export default function (data) {
  const page = 1 + Math.floor(Math.random() * 5);

  const list = http.get(`${BASE_URL}/trades?page=${page}&page_size=25`, { tags: { name: "list" } });
  check(list, {
    "list: 200": (r) => r.status === 200,
    "list: has items": (r) => r.json("items").length > 0,
  });

  const filter = http.get(
    `${BASE_URL}/trades?side=${pick(["BUY", "SELL"])}&instrument=${pick(INSTRUMENTS)}` +
      "&date_from=2026-11-01&date_to=2026-11-30&page_size=25",
    { tags: { name: "filter" } },
  );
  check(filter, { "filter: 200": (r) => r.status === 200 });

  const search = http.get(`${BASE_URL}/trades?q=${pick(TRADERS)}&page_size=25`, { tags: { name: "search" } });
  check(search, { "search: 200": (r) => r.status === 200 });

  sleep(1); // a person reads the page before the next click
}
