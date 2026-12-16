"""API test setup: a real Postgres database, emptied before every test.

Locally, start the database first (docker compose up -d db). The tests use
TEST_DATABASE_URL, by default the tradeflow_test database on localhost, and create
it if it does not exist. If Postgres cannot be reached the API tests are skipped,
unless REQUIRE_TEST_DB=1 (set in CI), where they fail instead.
"""

from __future__ import annotations

import os

import pytest
from sqlalchemy import create_engine, text
from sqlalchemy.engine import make_url

TEST_DB = os.getenv(
    "TEST_DATABASE_URL", "postgresql+psycopg://tradeflow:tradeflow@localhost:5432/tradeflow_test"
)
os.environ["DATABASE_URL"] = TEST_DB  # app.db reads this when it is first imported


def _ensure_database() -> str | None:
    """Create the test database if needed. Return an error message if Postgres is down."""
    url = make_url(TEST_DB)
    admin = create_engine(url.set(database="postgres"), isolation_level="AUTOCOMMIT")
    try:
        with admin.connect() as conn:
            exists = conn.scalar(
                text("SELECT 1 FROM pg_database WHERE datname = :n"), {"n": url.database}
            )
            if not exists:
                conn.execute(text(f'CREATE DATABASE "{url.database}"'))
    except Exception as exc:  # noqa: BLE001
        return str(exc).splitlines()[0]
    finally:
        admin.dispose()
    return None


_problem = _ensure_database()
if _problem:
    if os.getenv("REQUIRE_TEST_DB") == "1":
        raise RuntimeError(f"Test database not reachable: {_problem}")
    pytest.skip(f"Postgres not reachable, API tests skipped: {_problem}", allow_module_level=True)

from fastapi.testclient import TestClient  # noqa: E402

import app.models  # noqa: E402, F401
from app.db import Base, engine  # noqa: E402
from app.main import app  # noqa: E402


@pytest.fixture(scope="session", autouse=True)
def _schema():
    Base.metadata.drop_all(engine)
    Base.metadata.create_all(engine)
    yield
    Base.metadata.drop_all(engine)


@pytest.fixture(autouse=True)
def _empty_tables():
    tables = ", ".join(t.name for t in reversed(Base.metadata.sorted_tables))
    with engine.begin() as conn:
        conn.execute(text(f"TRUNCATE {tables} RESTART IDENTITY CASCADE"))


@pytest.fixture
def client() -> TestClient:
    return TestClient(app)


@pytest.fixture
def db_count():
    def count(table: str = "trades") -> int:
        with engine.connect() as conn:
            return conn.scalar(text(f"SELECT count(*) FROM {table}"))

    return count
