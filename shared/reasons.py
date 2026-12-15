"""Reject reasons: stable machine-readable keys (ADR-003).

The key is stored in rejected_rows.reason_code, returned by the API and asserted by
tests. The message is derived from the key and only ever shown to people.
Adding, renaming or removing a key changes three components: it needs two approvals.
"""

from enum import StrEnum


class RejectReason(StrEnum):
    MISSING_TRADE_ID = "missing_trade_id"
    DUPLICATE_TRADE_ID = "duplicate_trade_id"
    INVALID_TRADE_DATE = "invalid_trade_date"
    INVALID_SETTLEMENT_DATE = "invalid_settlement_date"
    MISSING_INSTRUMENT = "missing_instrument"
    INVALID_SIDE = "invalid_side"
    NON_POSITIVE_QUANTITY = "non_positive_quantity"
    NON_POSITIVE_PRICE = "non_positive_price"
    INVALID_CURRENCY = "invalid_currency"
    MISSING_COUNTERPARTY = "missing_counterparty"
    MISSING_TRADER = "missing_trader"


MESSAGES: dict[RejectReason, str] = {
    RejectReason.MISSING_TRADE_ID: "Trade ID is required.",
    RejectReason.DUPLICATE_TRADE_ID: "This trade ID already exists.",
    RejectReason.INVALID_TRADE_DATE: (
        "Trade date must be a valid date (YYYY-MM-DD), not in the future."
    ),
    RejectReason.INVALID_SETTLEMENT_DATE: (
        "Settlement date must be a valid date on or after the trade date."
    ),
    RejectReason.MISSING_INSTRUMENT: "Instrument is required.",
    RejectReason.INVALID_SIDE: "Side must be BUY or SELL.",
    RejectReason.NON_POSITIVE_QUANTITY: "Quantity must be a number greater than 0.",
    RejectReason.NON_POSITIVE_PRICE: "Price must be a number greater than 0.",
    RejectReason.INVALID_CURRENCY: "Currency must be a 3-letter code such as LKR or USD.",
    RejectReason.MISSING_COUNTERPARTY: "Counterparty is required.",
    RejectReason.MISSING_TRADER: "Trader is required.",
}

# Which form field each reason belongs to (for field-level API errors and the UI).
FIELD_OF: dict[RejectReason, str] = {
    RejectReason.MISSING_TRADE_ID: "trade_id",
    RejectReason.DUPLICATE_TRADE_ID: "trade_id",
    RejectReason.INVALID_TRADE_DATE: "trade_date",
    RejectReason.INVALID_SETTLEMENT_DATE: "settlement_date",
    RejectReason.MISSING_INSTRUMENT: "instrument",
    RejectReason.INVALID_SIDE: "side",
    RejectReason.NON_POSITIVE_QUANTITY: "quantity",
    RejectReason.NON_POSITIVE_PRICE: "price",
    RejectReason.INVALID_CURRENCY: "currency",
    RejectReason.MISSING_COUNTERPARTY: "counterparty",
    RejectReason.MISSING_TRADER: "trader",
}
