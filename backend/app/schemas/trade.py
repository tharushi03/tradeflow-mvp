"""What the API sends back for a trade."""

from datetime import date, datetime
from decimal import Decimal

from pydantic import BaseModel, ConfigDict, field_serializer


class TradeOut(BaseModel):
    model_config = ConfigDict(from_attributes=True)

    id: int
    trade_id: str
    trade_date: date
    settlement_date: date | None
    instrument: str
    side: str
    quantity: Decimal
    price: Decimal
    currency: str
    counterparty: str
    trader: str
    status: str
    created_at: datetime
    updated_at: datetime

    @field_serializer("quantity", "price")
    def _exact_number(self, value: Decimal) -> str:
        """Send money as an exact string without padding zeros: 195.500000 -> "195.5"."""
        return format(value.normalize(), "f")
