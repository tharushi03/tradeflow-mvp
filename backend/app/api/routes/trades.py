"""Trade endpoints.

POST /trades (TMS-12): create a trade.
GET /trades/{trade_id}, PUT /trades/{trade_id}, POST /trades/{trade_id}/cancel (TMS-16):
fetch, amend and cancel one trade. Trades are never deleted: cancel only sets the status.

Request bodies are checked with the shared rules
(shared/models.py, ADR-002). Any broken rule returns 422 with one error per field,
whose `type` is the reject reason key (ADR-003), for example:

    {"detail": [{"type": "non_positive_price", "loc": ["body", "price"],
                 "msg": "Price must be a number greater than 0.", "input": "0"}]}
"""

from typing import Annotated

from fastapi import APIRouter, Depends, HTTPException, status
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


# ------------------------------------------------------------------ TMS-16


def _get_or_404(session: Session, trade_id: str) -> Trade:
    trade = session.scalar(select(Trade).where(Trade.trade_id == trade_id))
    if trade is None:
        raise HTTPException(status.HTTP_404_NOT_FOUND, f"Trade {trade_id} not found.")
    return trade


@router.get(
    "/{trade_id}",
    response_model=TradeOut,
    summary="Get one trade",
    responses={404: {"description": "No trade with this ID"}},
)
def get_trade(trade_id: str, session: SessionDep) -> Trade:
    return _get_or_404(session, trade_id)


@router.put(
    "/{trade_id}",
    response_model=TradeOut,
    summary="Amend a trade",
    responses={
        404: {"description": "No trade with this ID"},
        409: {"description": "The trade is cancelled and can no longer be changed"},
        422: {"description": "A field breaks a rule; `type` is the reject reason"},
    },
)
def amend_trade(trade_id: str, payload: TradeIn, session: SessionDep) -> Trade:
    """Replace a trade's details. The status becomes AMENDED.

    The body is the full trade, checked with the same rules as create. Its trade_id
    must match the one in the URL: a trade ID cannot be changed.
    """
    trade = _get_or_404(session, trade_id)
    if payload.trade_id != trade.trade_id:
        raise RequestValidationError(
            [
                {
                    "type": "trade_id_immutable",
                    "loc": ("body", "trade_id"),
                    "msg": "Trade ID cannot be changed.",
                    "input": payload.trade_id,
                }
            ]
        )
    if trade.status == "CANCELLED":
        raise HTTPException(
            status.HTTP_409_CONFLICT, f"Trade {trade_id} is cancelled and cannot be amended."
        )

    for field, value in payload.model_dump(exclude={"trade_id"}).items():
        setattr(trade, field, value)
    trade.status = "AMENDED"
    session.commit()
    session.refresh(trade)
    return trade


@router.post(
    "/{trade_id}/cancel",
    response_model=TradeOut,
    summary="Cancel a trade",
    responses={404: {"description": "No trade with this ID"}},
)
def cancel_trade(trade_id: str, session: SessionDep) -> Trade:
    """Set the status to CANCELLED. The trade is kept, never deleted.

    Cancelling a trade that is already cancelled changes nothing and returns it as it is.
    """
    trade = _get_or_404(session, trade_id)
    if trade.status != "CANCELLED":
        trade.status = "CANCELLED"
        session.commit()
        session.refresh(trade)
    return trade
