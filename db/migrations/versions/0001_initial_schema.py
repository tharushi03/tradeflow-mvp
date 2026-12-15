"""initial schema: trades, import_runs, rejected_rows, audit_log (TMS-08)

Revision ID: 0001
Revises:
Create Date: 2026-12-15

"""

from collections.abc import Sequence

import sqlalchemy as sa
from alembic import op
from sqlalchemy.dialects import postgresql

# revision identifiers, used by Alembic.
revision: str = "0001"
down_revision: str | None = None
branch_labels: str | Sequence[str] | None = None
depends_on: str | Sequence[str] | None = None


def upgrade() -> None:
    # ---- import_runs (created first: trades and rejected_rows point at it) ----
    op.create_table(
        "import_runs",
        sa.Column("id", sa.BigInteger(), nullable=False),
        sa.Column("file_name", sa.String(255), nullable=False),
        sa.Column("file_format", sa.String(4), nullable=False),
        sa.Column("imported_by", sa.String(64), nullable=False),
        sa.Column("status", sa.String(10), server_default="RUNNING", nullable=False),
        sa.Column("total_rows", sa.Integer(), server_default="0", nullable=False),
        sa.Column("accepted_count", sa.Integer(), server_default="0", nullable=False),
        sa.Column("rejected_count", sa.Integer(), server_default="0", nullable=False),
        sa.Column(
            "started_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False
        ),
        sa.Column("finished_at", sa.DateTime(timezone=True), nullable=True),
        sa.PrimaryKeyConstraint("id", name=op.f("pk_import_runs")),
        sa.CheckConstraint(
            "file_format IN ('CSV', 'JSON')", name=op.f("ck_import_runs_file_format_valid")
        ),
        sa.CheckConstraint(
            "status IN ('RUNNING', 'COMPLETED', 'FAILED')", name=op.f("ck_import_runs_status_valid")
        ),
        sa.CheckConstraint(
            "total_rows >= 0 AND accepted_count >= 0 AND rejected_count >= 0",
            name=op.f("ck_import_runs_counts_non_negative"),
        ),
    )
    op.create_index(op.f("ix_import_runs_started_at"), "import_runs", ["started_at"])

    # ---- trades ----
    op.create_table(
        "trades",
        sa.Column("id", sa.BigInteger(), nullable=False),
        sa.Column("trade_id", sa.String(64), nullable=False),
        sa.Column("trade_date", sa.Date(), nullable=False),
        sa.Column("settlement_date", sa.Date(), nullable=True),
        sa.Column("instrument", sa.String(32), nullable=False),
        sa.Column("side", sa.String(4), nullable=False),
        sa.Column("quantity", sa.Numeric(20, 4), nullable=False),
        sa.Column("price", sa.Numeric(20, 6), nullable=False),
        sa.Column("currency", sa.CHAR(3), nullable=False),
        sa.Column("counterparty", sa.String(128), nullable=False),
        sa.Column("trader", sa.String(64), nullable=False),
        sa.Column("status", sa.String(10), server_default="NEW", nullable=False),
        sa.Column("import_run_id", sa.BigInteger(), nullable=True),
        sa.Column(
            "created_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False
        ),
        sa.Column(
            "updated_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False
        ),
        sa.PrimaryKeyConstraint("id", name=op.f("pk_trades")),
        sa.UniqueConstraint("trade_id", name=op.f("uq_trades_trade_id")),
        sa.ForeignKeyConstraint(
            ["import_run_id"],
            ["import_runs.id"],
            name=op.f("fk_trades_import_run_id_import_runs"),
            ondelete="SET NULL",
        ),
        sa.CheckConstraint("side IN ('BUY', 'SELL')", name=op.f("ck_trades_side_valid")),
        sa.CheckConstraint(
            "status IN ('NEW', 'AMENDED', 'CANCELLED')", name=op.f("ck_trades_status_valid")
        ),
        sa.CheckConstraint("quantity > 0", name=op.f("ck_trades_quantity_positive")),
        sa.CheckConstraint("price > 0", name=op.f("ck_trades_price_positive")),
        sa.CheckConstraint("currency ~ '^[A-Z]{3}$'", name=op.f("ck_trades_currency_iso")),
        sa.CheckConstraint(
            "settlement_date IS NULL OR settlement_date >= trade_date",
            name=op.f("ck_trades_settlement_after_trade"),
        ),
    )
    op.create_index(op.f("ix_trades_trade_date"), "trades", ["trade_date"])
    op.create_index(op.f("ix_trades_instrument"), "trades", ["instrument"])
    op.create_index(op.f("ix_trades_side"), "trades", ["side"])
    op.create_index(op.f("ix_trades_status"), "trades", ["status"])
    op.create_index(op.f("ix_trades_import_run_id"), "trades", ["import_run_id"])

    # ---- rejected_rows ----
    op.create_table(
        "rejected_rows",
        sa.Column("id", sa.BigInteger(), nullable=False),
        sa.Column("import_run_id", sa.BigInteger(), nullable=False),
        sa.Column("row_number", sa.Integer(), nullable=False),
        sa.Column("raw_data", postgresql.JSONB(astext_type=sa.Text()), nullable=False),
        sa.Column("reason_code", sa.String(64), nullable=False),
        sa.Column("reason_detail", sa.Text(), nullable=True),
        sa.Column(
            "created_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False
        ),
        sa.PrimaryKeyConstraint("id", name=op.f("pk_rejected_rows")),
        sa.ForeignKeyConstraint(
            ["import_run_id"],
            ["import_runs.id"],
            name=op.f("fk_rejected_rows_import_run_id_import_runs"),
            ondelete="CASCADE",
        ),
    )
    op.create_index(op.f("ix_rejected_rows_import_run_id"), "rejected_rows", ["import_run_id"])
    op.create_index(op.f("ix_rejected_rows_reason_code"), "rejected_rows", ["reason_code"])

    # ---- audit_log ----
    op.create_table(
        "audit_log",
        sa.Column("id", sa.BigInteger(), nullable=False),
        sa.Column("trade_id", sa.BigInteger(), nullable=False),
        sa.Column("action", sa.String(10), nullable=False),
        sa.Column("changed_by", sa.String(64), nullable=False),
        sa.Column(
            "changed_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False
        ),
        sa.Column("old_values", postgresql.JSONB(astext_type=sa.Text()), nullable=True),
        sa.Column("new_values", postgresql.JSONB(astext_type=sa.Text()), nullable=True),
        sa.PrimaryKeyConstraint("id", name=op.f("pk_audit_log")),
        sa.ForeignKeyConstraint(
            ["trade_id"],
            ["trades.id"],
            name=op.f("fk_audit_log_trade_id_trades"),
            ondelete="RESTRICT",
        ),
        sa.CheckConstraint(
            "action IN ('CREATE', 'AMEND', 'CANCEL', 'IMPORT')",
            name=op.f("ck_audit_log_action_valid"),
        ),
    )
    op.create_index("ix_audit_log_trade_changed", "audit_log", ["trade_id", "changed_at"])


def downgrade() -> None:
    # Reverse order of creation: children before parents.
    op.drop_index("ix_audit_log_trade_changed", table_name="audit_log")
    op.drop_table("audit_log")

    op.drop_index(op.f("ix_rejected_rows_reason_code"), table_name="rejected_rows")
    op.drop_index(op.f("ix_rejected_rows_import_run_id"), table_name="rejected_rows")
    op.drop_table("rejected_rows")

    op.drop_index(op.f("ix_trades_import_run_id"), table_name="trades")
    op.drop_index(op.f("ix_trades_status"), table_name="trades")
    op.drop_index(op.f("ix_trades_side"), table_name="trades")
    op.drop_index(op.f("ix_trades_instrument"), table_name="trades")
    op.drop_index(op.f("ix_trades_trade_date"), table_name="trades")
    op.drop_table("trades")

    op.drop_index(op.f("ix_import_runs_started_at"), table_name="import_runs")
    op.drop_table("import_runs")
