"use client";

// Skeleton home page (TMS-07). Calls the API's /health so we can see the UI → API → DB chain works.
// Real screens (/trades, /imports) land with #18, #23, #28, #29.

import Link from "next/link";
import { useEffect, useState } from "react";

const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:8000";

type Health = { status: string; db: string } | null;

export default function Home() {
  const [health, setHealth] = useState<Health>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    fetch(`${API_URL}/health`)
      .then((res) => res.json())
      .then(setHealth)
      .catch((err) => setError(String(err)));
  }, []);

  return (
    <main>
      <h1>TradeFlow</h1>
      <p>
        <Link href="/trades">Go to trades →</Link>
      </p>
      <h2>API health</h2>
      {error && <p style={{ color: "crimson" }}>Cannot reach API at {API_URL}: {error}</p>}
      {!error && !health && <p>Checking…</p>}
      {health && (
        <p>
          API: <strong>{health.status}</strong> · Database: <strong>{health.db}</strong>
        </p>
      )}
    </main>
  );
}
