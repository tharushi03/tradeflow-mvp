// Performance test (TMS-34): import a 100,000-row file and measure how long it takes.
//
// Needs the upload endpoint POST /imports (TMS-22). Until it exists, this script stops at the
// start with a clear message instead of failing on every request.
//
//   python pipeline/sample_data/generate.py          (makes sample-data/trades_valid_100k.csv)
//   docker compose up --build -d --wait
//   k6 run -e FILE=../../sample-data/trades_valid_100k.csv tests/performance/import-100k.js
//
// BASE_URL   the API (default http://localhost:8000)
// FILE       the file to upload, relative to this script (default the 100k sample file)
// MAX_TIME   the gate: the import must finish within this many seconds (default 120)

import http from "k6/http";
import { check } from "k6";
import exec from "k6/execution";

const BASE_URL = __ENV.BASE_URL || "http://localhost:8000";
const FILE = __ENV.FILE || "../../sample-data/trades_valid_100k.csv";
const MAX_SECONDS = Number(__ENV.MAX_TIME || 120);

// k6 reads files when the script starts, not inside the test.
const content = open(FILE, "b");

export const options = {
  scenarios: { import: { executor: "shared-iterations", vus: 1, iterations: 1, maxDuration: "10m" } },
  thresholds: {
    "http_req_duration{name:import}": [`max<${MAX_SECONDS * 1000}`],
    checks: ["rate==1"],
  },
};

export function setup() {
  const probe = http.get(`${BASE_URL}/imports`, { tags: { name: "probe" } });
  if (probe.status === 404 || probe.status === 405) {
    exec.test.abort("POST /imports does not exist yet (TMS-22). Build the upload endpoint first.");
  }
}

export default function () {
  const response = http.post(
    `${BASE_URL}/imports`,
    { file: http.file(content, FILE.split("/").pop(), "text/csv") },
    { timeout: "10m", tags: { name: "import" } },
  );

  const rows = 100000;
  const seconds = response.timings.duration / 1000;
  console.log(`Import took ${seconds.toFixed(1)} s: ${Math.round(rows / seconds).toLocaleString()} rows per second`);

  check(response, {
    "import: accepted (200 or 201)": (r) => r.status === 200 || r.status === 201,
    "import: every row accepted": (r) => r.status < 300 && Number(r.json("accepted")) === rows,
  });
}
