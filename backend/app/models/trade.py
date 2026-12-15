from datetime import date, datetime
from decimal import Decimal

from sqlalchemy import (
    CHAR,
    BigInteger,
    CheckConstraint,
    Date,
    DateTime,
    ForeignKey,
    Numeric,
    String,
    func,
)
from sqlalchemy.orm import Mapped, mapped_column

from app.db import Base

SIDES = ("BUY", "SELL")
STATUSES = ("NEW", "AMENDED", "CANCELLED")


class Trade(Base):
    """One row per trade. Cancelled trades stay with status = CANCELLED (never hard-deleted).

    "trade_date not in the future" is enforced in the validation layer (#17),
    because Postgres CHECK constraints cannot use now().
    """

    __tablename__ = "trades"
    __table_args__ = (
        CheckConstraint("side IN ('BUY', 'SELL')", name="side_valid"),
        CheckConstraint("status IN ('NEW', 'AMENDED', 'CANCELLED')", name="status_valid"),
        CheckConstraint("quantity > 0", name="quantity_positive"),
        CheckConstraint("price > 0", name="price_positive"),
        CheckConstraint("currency ~ '^[A-Z]{3}$'", name="currency_iso"),
        CheckConstraint(
            "settlement_date IS NULL OR settlement_date >= trade_date",
            name="settlement_after_trade",
        ),
    )

    id: Mapped[int] = mapped_column(BigInteger, primary_key=True)
    trade_id: Mapped[str] = mapped_column(String(64), unique=True, nullable=False)
    trade_date: Mapped[date] = mapped_column(Date, nullable=False, index=True)
    settlement_date: Mapped[date | None] = mapped_column(Date)
    instrument: Mapped[str] = mapped_column(String(32), nullable=False, index=True)
    side: Mapped[str] = mapped_column(String(4), nullable=False, index=True)
    quantity: Mapped[Decimal] = mapped_column(Numeric(20, 4), nullable=False)
    price: Mapped[Decimal] = mapped_column(Numeric(20, 6), nullable=False)
    currency: Mapped[str] = mapped_column(CHAR(3), nullable=False)
    counterparty: Mapped[str] = mapped_column(String(128), nullable=False)
    trader: Mapped[str] = mapped_column(String(64), nullable=False)
    status: Mapped[str] = mapped_column(
        String(10), nullable=False, server_default="NEW", index=True
    )
    import_run_id: Mapped[int | None] = mapped_column(
        BigInteger, ForeignKey("import_runs.id", ondelete="SET NULL"), index=True
    )
    created_at: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), nullable=False, server_default=func.now()
    )
    updated_at: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), nullable=False, server_default=func.now(), onupdate=func.now()
    )
