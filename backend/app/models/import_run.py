from datetime import datetime

from sqlalchemy import BigInteger, CheckConstraint, DateTime, Integer, String, func
from sqlalchemy.orm import Mapped, mapped_column

from app.db import Base


class ImportRun(Base):
    """One row per uploaded file: who, when, and how many rows were accepted / rejected."""

    __tablename__ = "import_runs"
    __table_args__ = (
        CheckConstraint("file_format IN ('CSV', 'JSON')", name="file_format_valid"),
        CheckConstraint("status IN ('RUNNING', 'COMPLETED', 'FAILED')", name="status_valid"),
        CheckConstraint(
            "total_rows >= 0 AND accepted_count >= 0 AND rejected_count >= 0",
            name="counts_non_negative",
        ),
    )

    id: Mapped[int] = mapped_column(BigInteger, primary_key=True)
    file_name: Mapped[str] = mapped_column(String(255), nullable=False)
    file_format: Mapped[str] = mapped_column(String(4), nullable=False)
    imported_by: Mapped[str] = mapped_column(String(64), nullable=False)
    status: Mapped[str] = mapped_column(String(10), nullable=False, server_default="RUNNING")
    total_rows: Mapped[int] = mapped_column(Integer, nullable=False, server_default="0")
    accepted_count: Mapped[int] = mapped_column(Integer, nullable=False, server_default="0")
    rejected_count: Mapped[int] = mapped_column(Integer, nullable=False, server_default="0")
    started_at: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), nullable=False, server_default=func.now(), index=True
    )
    finished_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True))
