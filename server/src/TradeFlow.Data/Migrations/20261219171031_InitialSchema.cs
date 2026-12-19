using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TradeFlow.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "import_runs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    file_format = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    imported_by = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "RUNNING"),
                    total_rows = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    accepted_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    rejected_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_runs", x => x.id);
                    table.CheckConstraint("ck_import_runs_counts_non_negative", "total_rows >= 0 AND accepted_count >= 0 AND rejected_count >= 0");
                    table.CheckConstraint("ck_import_runs_file_format_valid", "file_format IN ('CSV', 'JSON')");
                    table.CheckConstraint("ck_import_runs_status_valid", "status IN ('RUNNING', 'COMPLETED', 'FAILED')");
                });

            migrationBuilder.CreateTable(
                name: "rejected_rows",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    import_run_id = table.Column<long>(type: "bigint", nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    raw_data = table.Column<string>(type: "jsonb", nullable: false),
                    reason_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    reason_detail = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rejected_rows", x => x.id);
                    table.ForeignKey(
                        name: "fk_rejected_rows_import_run_id_import_runs",
                        column: x => x.import_run_id,
                        principalTable: "import_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "trades",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    trade_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    trade_date = table.Column<DateOnly>(type: "date", nullable: false),
                    settlement_date = table.Column<DateOnly>(type: "date", nullable: true),
                    instrument = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    side = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false),
                    price = table.Column<decimal>(type: "numeric(20,6)", precision: 20, scale: 6, nullable: false),
                    currency = table.Column<string>(type: "character(3)", nullable: false),
                    counterparty = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    trader = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "NEW"),
                    import_run_id = table.Column<long>(type: "bigint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trades", x => x.id);
                    table.CheckConstraint("ck_trades_currency_iso", "currency ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_trades_price_positive", "price > 0");
                    table.CheckConstraint("ck_trades_quantity_positive", "quantity > 0");
                    table.CheckConstraint("ck_trades_settlement_after_trade", "settlement_date IS NULL OR settlement_date >= trade_date");
                    table.CheckConstraint("ck_trades_side_valid", "side IN ('BUY', 'SELL')");
                    table.CheckConstraint("ck_trades_status_valid", "status IN ('NEW', 'AMENDED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "fk_trades_import_run_id_import_runs",
                        column: x => x.import_run_id,
                        principalTable: "import_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    trade_id = table.Column<long>(type: "bigint", nullable: false),
                    action = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    changed_by = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    old_values = table.Column<string>(type: "jsonb", nullable: true),
                    new_values = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => x.id);
                    table.CheckConstraint("ck_audit_log_action_valid", "action IN ('CREATE', 'AMEND', 'CANCEL', 'IMPORT')");
                    table.ForeignKey(
                        name: "fk_audit_log_trade_id_trades",
                        column: x => x.trade_id,
                        principalTable: "trades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_trade_changed",
                table: "audit_log",
                columns: new[] { "trade_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_import_runs_started_at",
                table: "import_runs",
                column: "started_at");

            migrationBuilder.CreateIndex(
                name: "ix_rejected_rows_import_run_id",
                table: "rejected_rows",
                column: "import_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_rejected_rows_reason_code",
                table: "rejected_rows",
                column: "reason_code");

            migrationBuilder.CreateIndex(
                name: "ix_trades_import_run_id",
                table: "trades",
                column: "import_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_trades_instrument",
                table: "trades",
                column: "instrument");

            migrationBuilder.CreateIndex(
                name: "ix_trades_side",
                table: "trades",
                column: "side");

            migrationBuilder.CreateIndex(
                name: "ix_trades_status",
                table: "trades",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_trades_trade_date",
                table: "trades",
                column: "trade_date");

            migrationBuilder.CreateIndex(
                name: "uq_trades_trade_id",
                table: "trades",
                column: "trade_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "rejected_rows");

            migrationBuilder.DropTable(
                name: "trades");

            migrationBuilder.DropTable(
                name: "import_runs");
        }
    }
}
