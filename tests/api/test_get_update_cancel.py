"""GET, PUT and cancel for one trade (TMS-16).

Done when: cancel sets status CANCELLED; nothing is hard-deleted.
"""

from __future__ import annotations

import pytest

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


@pytest.fixture
def trade(client):
    response = client.post("/trades", json=GOOD)
    assert response.status_code == 201
    return response.json()


# ------------------------------------------------------------------ GET


def test_get_a_trade(client, trade):
    response = client.get("/trades/T1001")
    assert response.status_code == 200
    assert response.json() == trade


def test_get_unknown_trade_is_404(client):
    response = client.get("/trades/NOPE")
    assert response.status_code == 404
    assert "NOPE" in response.json()["detail"]


# ------------------------------------------------------------------ PUT (amend)


def test_amend_changes_fields_and_sets_status_amended(client, trade, db_count):
    response = client.put("/trades/T1001", json={**GOOD, "price": "200", "quantity": 750})
    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "AMENDED"
    assert body["price"] == "200"
    assert body["quantity"] == "750"
    assert body["id"] == trade["id"]
    assert body["created_at"] == trade["created_at"]
    assert db_count() == 1
    assert client.get("/trades/T1001").json()["price"] == "200"


def test_amend_uses_the_same_rules_as_create(client, trade):
    response = client.put("/trades/T1001", json={**GOOD, "price": 0, "side": "HOLD"})
    assert response.status_code == 422
    errors = {(e["loc"][-1], e["type"]) for e in response.json()["detail"]}
    assert errors == {("price", "non_positive_price"), ("side", "invalid_side")}
    assert client.get("/trades/T1001").json()["status"] == "NEW"  # nothing changed


def test_trade_id_cannot_be_changed(client, trade):
    response = client.put("/trades/T1001", json={**GOOD, "trade_id": "T9999"})
    assert response.status_code == 422
    assert response.json()["detail"][0]["type"] == "trade_id_immutable"


def test_amend_unknown_trade_is_404(client):
    assert client.put("/trades/NOPE", json={**GOOD, "trade_id": "NOPE"}).status_code == 404


def test_cancelled_trade_cannot_be_amended(client, trade):
    client.post("/trades/T1001/cancel")
    response = client.put("/trades/T1001", json={**GOOD, "price": "200"})
    assert response.status_code == 409
    assert client.get("/trades/T1001").json()["price"] == "195.5"


# ------------------------------------------------------------------ cancel


def test_cancel_sets_status_and_keeps_the_trade(client, trade, db_count):
    response = client.post("/trades/T1001/cancel")
    assert response.status_code == 200
    assert response.json()["status"] == "CANCELLED"
    assert db_count() == 1  # never hard-deleted
    got = client.get("/trades/T1001").json()
    assert got["status"] == "CANCELLED"
    assert got["price"] == trade["price"]


def test_cancel_twice_is_harmless(client, trade):
    first = client.post("/trades/T1001/cancel").json()
    second = client.post("/trades/T1001/cancel")
    assert second.status_code == 200
    assert second.json() == first


def test_cancel_unknown_trade_is_404(client):
    assert client.post("/trades/NOPE/cancel").status_code == 404


def test_there_is_no_delete(client, trade, db_count):
    assert client.delete("/trades/T1001").status_code == 405
    assert db_count() == 1
