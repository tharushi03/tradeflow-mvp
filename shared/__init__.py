"""Shared trade validation: one source of truth for the rules (ADR-002, ADR-003).

Used by the API (trade form), the import pipeline (uploaded files) and the tests.
This is a leaf package: it must never import from backend/ or pipeline/.
"""

from shared.reasons import MESSAGES, RejectReason
from shared.rules import duplicate_trade_ids, validate_row

__all__ = ["MESSAGES", "RejectReason", "duplicate_trade_ids", "validate_row"]
