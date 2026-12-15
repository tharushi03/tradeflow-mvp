"""The trade validation rules, written once (ADR-002).

Each rule looks at one trade and returns a RejectReason, or None when the value is fine.
Inputs may be strings (from an imported file) or typed values (from the API).

Rules are strict on purpose and match the database constraints:
- side must be exactly BUY or SELL; currency exactly three capital letters
- dates must be YYYY-MM-DD; settlement_date is optional
- quantity and price must be numbers > 0 (a non-number counts as not positive)

Uniqueness of trade_id needs more than one row, so it is a separate function.
"""

from __future__ import annotations

import re
from collections.abc import Callable, Iterable, Mapping
from datetime import date
from decimal import Decimal, InvalidOperation
from typing import Any

from shared.reasons import RejectReason

SIDES = frozenset({"BUY", "SELL"})
_CURRENCY = re.compile(r"[A-Z]{3}")


# ------------------------------------------------------------------ value helpers


def _text(value: Any) -> str:
    return "" if value is None else str(value).strip()


def _as_date(value: Any) -> date | None:
    if isinstance(value, date):
        return value
    text = _text(value)
    if not re.fullmatch(r"\d{4}-\d{2}-\d{2}", text):
        return None
    try:
        return date.fromisoformat(text)
    except ValueError:
        return None


def _as_positive_decimal(value: Any) -> Decimal | None:
    if isinstance(value, bool):
        return None
    try:
        number = Decimal(_text(value))
    except InvalidOperation:
        return None
    if not number.is_finite() or number <= 0:
        return None
    return number


# ------------------------------------------------------------------ one rule per check


def check_trade_id(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    return None if _text(trade.get("trade_id")) else RejectReason.MISSING_TRADE_ID


def check_trade_date(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    d = _as_date(trade.get("trade_date"))
    if d is None or d > today:
        return RejectReason.INVALID_TRADE_DATE
    return None


def check_settlement_date(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    raw = trade.get("settlement_date")
    if not _text(raw):
        return None  # optional
    settle = _as_date(raw)
    if settle is None:
        return RejectReason.INVALID_SETTLEMENT_DATE
    trade_day = _as_date(trade.get("trade_date"))
    if trade_day is not None and settle < trade_day:
        return RejectReason.INVALID_SETTLEMENT_DATE
    return None


def check_instrument(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    return None if _text(trade.get("instrument")) else RejectReason.MISSING_INSTRUMENT


def check_side(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    return None if _text(trade.get("side")) in SIDES else RejectReason.INVALID_SIDE


def check_quantity(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    ok = _as_positive_decimal(trade.get("quantity"))
    return None if ok is not None else RejectReason.NON_POSITIVE_QUANTITY


def check_price(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    ok = _as_positive_decimal(trade.get("price"))
    return None if ok is not None else RejectReason.NON_POSITIVE_PRICE


def check_currency(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    ok = _CURRENCY.fullmatch(_text(trade.get("currency")))
    return None if ok else RejectReason.INVALID_CURRENCY


def check_counterparty(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    return None if _text(trade.get("counterparty")) else RejectReason.MISSING_COUNTERPARTY


def check_trader(trade: Mapping[str, Any], today: date) -> RejectReason | None:
    return None if _text(trade.get("trader")) else RejectReason.MISSING_TRADER


# Field order: the first reason in a result is the one to show first.
ROW_RULES: tuple[Callable[[Mapping[str, Any], date], RejectReason | None], ...] = (
    check_trade_id,
    check_trade_date,
    check_settlement_date,
    check_instrument,
    check_side,
    check_quantity,
    check_price,
    check_currency,
    check_counterparty,
    check_trader,
)


def validate_row(trade: Mapping[str, Any], today: date | None = None) -> list[RejectReason]:
    """Every rule a single trade breaks, in field order. An empty list means valid.

    `today` decides "not in the future"; pass it in tests to keep them stable.
    """
    today = today or date.today()
    return [reason for rule in ROW_RULES if (reason := rule(trade, today)) is not None]


def duplicate_trade_ids(
    trades: Iterable[Mapping[str, Any]], existing_ids: Iterable[str] = ()
) -> list[int]:
    """Positions (from 0) of trades whose trade_id was already seen.

    The first time an ID appears it is kept; every later copy is a duplicate.
    `existing_ids` are IDs already in the database. Blank IDs are left to check_trade_id.
    """
    seen = {_text(i) for i in existing_ids}
    duplicates: list[int] = []
    for position, trade in enumerate(trades):
        trade_id = _text(trade.get("trade_id"))
        if not trade_id:
            continue
        if trade_id in seen:
            duplicates.append(position)
        else:
            seen.add(trade_id)
    return duplicates
