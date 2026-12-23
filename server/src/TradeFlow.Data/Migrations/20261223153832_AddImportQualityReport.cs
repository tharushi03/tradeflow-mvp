using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradeFlow.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddImportQualityReport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "quality_report",
                table: "import_runs",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "quality_report",
                table: "import_runs");
        }
    }
}
