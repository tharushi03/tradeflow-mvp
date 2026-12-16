"""POST /trades (TMS-12).

Done when: invalid fields return 422 with field-level errors.
"""

from __future__ import annotations

from datetime import date, timedelta

GOOD = {
    "trade_id": "T1001",
    "trade_date": "2026-11-20",
    "settlement_date": "2026-11-24",
    "instrument": "JKH.N0000",
    "side": "BUY",
    "quantity": 500,
    "price": "195.50",
    "currency": "LKR",
    "counterparty": "ABC Securities",
    "trader": "Nimal",
}


def errors_of(response) -> set[tuple[str, str]]:
    """{(field, reason key)} from a 422 response."""
    return {(e["loc"][-1], e["type"]) for e in response.json()["detail"]}


# ------------------------------------------------------------------ happy path


def test_create_trade_returns_201_and_the_saved_trade(client, db_count):
    response = client.post("/trades", json=GOOD)
    assert response.status_code == 201
    body = response.json()
    assert body["id"] > 0
    assert body["trade_id"] == "T1001"
    assert body["status"] == "NEW"
    assert body["price"] == "195.5"
    assert body["quantity"] == "500"
    assert body["created_at"]
    assert db_count() == 1


def test_status_from_the_client_is_ignored(client):
    response = client.post("/trades", json={**GOOD, "status": "CANCELLED"})
    assert response.json()["status"] == "NEW"


def test_settlement_date_is_optional(client):
    response = client.post("/trades", json={**GOOD, "settlement_date": None})
    assert response.status_code == 201
    assert response.json()["settlement_date"] is None


def test_exact_decimals_are_kept(client):
    response = client.post("/trades", json={**GOOD, "price": "0.123456", "quantity": "2.5"})
    assert response.json()["price"] == "0.123456"
    assert response.json()["quantity"] == "2.5"


def test_text_is_trimmed(client):
    response = client.post("/trades", json={**GOOD, "trader": "  Nimal  "})
    assert response.json()["trader"] == "Nimal"


# ------------------------------------------------------------------ 422 field-level errors


def test_each_broken_field_gets_its_own_error(client, db_count):
    response = client.post("/trades", json={**GOOD, "price": 0, "side": "HOLD"})
    assert response.status_code == 422
    assert errors_of(response) == {("price", "non_positive_price"), ("side", "invalid_side")}
    assert all(e["msg"] for e in response.json()["detail"])
    assert db_count() == 0


def test_every_rule_returns_its_reason_key(client):
    tomorrow = (date.today() + timedelta(days=1)).isoformat()
    cases = {
        "trade_id": ("", "missing_trade_id"),
        "trade_date": (tomorrow, "invalid_trade_date"),
        "settlement_date": ("2026-11-01", "invalid_settlement_date"),
        "instrument": ("", "missing_instrument"),
        "side": ("buy", "invalid_side"),
        "quantity": (-5, "non_positive_quantity"),
        "price": ("abc", "non_positive_price"),
        "currency": ("RUPEES", "invalid_currency"),
        "counterparty": ("  ", "missing_counterparty"),
        "trader": (None, "missing_trader"),
    }
    for field, (value, reason) in cases.items():
        body = {**GOOD, field: value}
        if field == "trade_date":
            body["settlement_date"] = None
        response = client.post("/trades", json=body)
        assert response.status_code == 422, field
        assert errors_of(response) == {(field, reason)}, field


def test_missing_fields_are_reported(client):
    body = {k: v for k, v in GOOD.items() if k not in ("trader", "currency")}
    response = client.post("/trades", json=body)
    assert response.status_code == 422
    assert errors_of(response) == {("currency", "invalid_currency"), ("trader", "missing_trader")}


def test_body_must_be_a_json_object(client):
    assert client.post("/trades", json=["not", "a", "trade"]).status_code == 422


# ------------------------------------------------------------------ duplicates


def test_duplicate_trade_id_is_rejected(client, db_count):
    assert client.post("/trades", json=GOOD).status_code == 201
    response = client.post("/trades", json={**GOOD, "price": "200"})
    assert response.status_code == 422
    assert errors_of(response) == {("trade_id", "duplicate_trade_id")}
    assert db_count() == 1
