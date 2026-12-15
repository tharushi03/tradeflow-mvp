"""Pydantic schema for a trade (ADR-002), built on the shared rules.

The API uses TradeIn for POST/PUT bodies. A broken rule becomes a 422 error on the
right field, with the reject key as its error type, e.g.
    {"loc": ["body", "price"], "type": "non_positive_price", "msg": "Price must be ..."}
"""

from __future__ import annotations

from datetime import date
from decimal import Decimal
from typing import Any, Literal

from pydantic import BaseModel, ConfigDict, model_validator
from pydantic_core import InitErrorDetails, PydanticCustomError, ValidationError

from shared.reasons import FIELD_OF, MESSAGES
from shared.rules import validate_row


class TradeIn(BaseModel):
    """A trade as entered by a user or read from a file, after it passes every rule."""

    model_config = ConfigDict(str_strip_whitespace=True, extra="ignore")

    trade_id: str
    trade_date: date
    settlement_date: date | None = None
    instrument: str
    side: Literal["BUY", "SELL"]
    quantity: Decimal
    price: Decimal
    currency: str
    counterparty: str
    trader: str

    @model_validator(mode="wrap")
    @classmethod
    def _apply_shared_rules(cls, data: Any, handler):
        if isinstance(data, dict):
            reasons = validate_row(data)
            if reasons:
                raise ValidationError.from_exception_data(
                    cls.__name__,
                    [
                        InitErrorDetails(
                            type=PydanticCustomError(str(r), MESSAGES[r]),
                            loc=(FIELD_OF[r],),
                            input=data.get(FIELD_OF[r]),
                        )
                        for r in reasons
                    ],
                )
            data = {k: (None if v == "" else v) for k, v in data.items()}
        return handler(data)
