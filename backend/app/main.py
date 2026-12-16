"""TradeFlow API.

/health (TMS-07), POST /trades (TMS-12). More trade and import endpoints land with #13 onwards.
"""

import os

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse
from sqlalchemy import text

from app.api.routes.trades import router as trades_router
from app.db import engine

CORS_ORIGINS = os.getenv("CORS_ORIGINS", "http://localhost:3000").split(",")

app = FastAPI(title="TradeFlow API", version="0.1.0")

app.add_middleware(
    CORSMiddleware,
    allow_origins=CORS_ORIGINS,
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(trades_router)


@app.get("/health")
def health() -> JSONResponse:
    """Liveness + readiness: 200 when the API is up and can reach Postgres, 503 otherwise."""
    try:
        with engine.connect() as conn:
            conn.execute(text("SELECT 1"))
    except Exception as exc:  # noqa: BLE001 — any DB failure means "not ready"
        return JSONResponse(
            status_code=503,
            content={"status": "error", "db": "unreachable", "detail": str(exc)[:200]},
        )
    return JSONResponse(status_code=200, content={"status": "ok", "db": "ok"})
