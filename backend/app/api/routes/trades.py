"""Trade endpoints.

POST /trades (TMS-12): create a trade. The body is checked with the shared rules
(shared/models.py, ADR-002). Any broken rule returns 422 with one error per field,
whose `type` is the reject reason key (ADR-003), for example:

    {"detail": [{"type": "non_positive_price", "loc": ["body", "price"],
                 "msg": "Price must be a number greater than 0.", "input": "0"}]}
"""

from typing import Annotated

from fastapi import APIRouter, Depends, status
from fastapi.exceptions import RequestValidationError
from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from app.db import get_session
from app.models import Trade
from app.schemas.trade import TradeOut
from shared.models import TradeIn
from shared.reasons import MESSAGES, RejectReason

router = APIRouter(prefix="/trades", tags=["trades"])

SessionDep = Annotated[Session, Depends(get_session)]


def _duplicate_trade_id(trade_id: str) -> RequestValidationError:
    reason = RejectReason.DUPLICATE_TRADE_ID
    return RequestValidationError(
        [
            {
                "type": str(reason),
                "loc": ("body", "trade_id"),
                "msg": MESSAGES[reason],
                "input": trade_id,
            }
        ]
    )


@router.post(
    "",
    status_code=status.HTTP_201_CREATED,
    response_model=TradeOut,
    summary="Create a trade",
    responses={422: {"description": "A field breaks a rule; `type` is the reject reason"}},
)
def create_trade(payload: TradeIn, session: SessionDep) -> Trade:
    """Record a new trade. A new trade always starts with status NEW."""
    if session.scalar(select(Trade.id).where(Trade.trade_id == payload.trade_id)) is not None:
        raise _duplicate_trade_id(payload.trade_id)

    trade = Trade(**payload.model_dump(), status="NEW")
    session.add(trade)
    try:
        session.commit()
    except IntegrityError:  # two requests with the same trade_id at the same moment
        session.rollback()
        raise _duplicate_trade_id(payload.trade_id) from None
    session.refresh(trade)
    return trade
