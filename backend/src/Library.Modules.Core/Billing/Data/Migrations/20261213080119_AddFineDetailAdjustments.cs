using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Library.Modules.Core.Billing.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFineDetailAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CapReduction",
                schema: "billing",
                table: "FineDetails",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "FloorAdjustment",
                schema: "billing",
                table: "FineDetails",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_FineDetails_CapReduction",
                schema: "billing",
                table: "FineDetails",
                sql: "\"CapReduction\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FineDetails_FloorAdjustment",
                schema: "billing",
                table: "FineDetails",
                sql: "\"FloorAdjustment\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_FineDetails_CapReduction",
                schema: "billing",
                table: "FineDetails");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FineDetails_FloorAdjustment",
                schema: "billing",
                table: "FineDetails");

            migrationBuilder.DropColumn(
                name: "CapReduction",
                schema: "billing",
                table: "FineDetails");

            migrationBuilder.DropColumn(
                name: "FloorAdjustment",
                schema: "billing",
                table: "FineDetails");
        }
    }
}
