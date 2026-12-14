using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Library.Modules.Core.Billing.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFineDetailsAndUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Notes",
                schema: "billing",
                table: "Fines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FineDetails",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FineId = table.Column<long>(type: "bigint", nullable: false),
                    LoanSlipDetailId = table.Column<long>(type: "bigint", nullable: false),
                    LoanSlipId = table.Column<long>(type: "bigint", nullable: true),
                    BookCopyId = table.Column<int>(type: "integer", nullable: true),
                    BookTitleSnapshot = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    BarcodeSnapshot = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LoanDateSnapshot = table.Column<DateOnly>(type: "date", nullable: true),
                    FineType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    OverdueDays = table.Column<int>(type: "integer", nullable: false),
                    DueDateSnapshot = table.Column<DateOnly>(type: "date", nullable: false),
                    CalculatedForDate = table.Column<DateOnly>(type: "date", nullable: false),
                    BookValueSnapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    DailyRateSnapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CapMultiplierSnapshot = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    CalculatedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FineDetails", x => x.Id);
                    table.CheckConstraint("CK_FineDetails_CalculatedAmount", "\"CalculatedAmount\" > 0");
                    table.CheckConstraint("CK_FineDetails_CapMultiplierSnapshot", "\"CapMultiplierSnapshot\" > 0");
                    table.CheckConstraint("CK_FineDetails_DailyRateSnapshot", "\"DailyRateSnapshot\" > 0");
                    table.CheckConstraint("CK_FineDetails_FineType", "\"FineType\" IN ('Overdue', 'Compensation', 'Other')");
                    table.CheckConstraint("CK_FineDetails_OverdueDays", "\"OverdueDays\" > 0");
                    table.ForeignKey(
                        name: "FK_FineDetails_Fines_FineId",
                        column: x => x.FineId,
                        principalSchema: "billing",
                        principalTable: "Fines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Fines_LoanSlipDetailId_ActiveOverdue",
                schema: "billing",
                table: "Fines",
                column: "LoanSlipDetailId",
                unique: true,
                filter: "\"LoanSlipDetailId\" IS NOT NULL AND \"FineType\" = 'Overdue' AND \"Status\" <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_FineDetails_FineId",
                schema: "billing",
                table: "FineDetails",
                column: "FineId");

            migrationBuilder.CreateIndex(
                name: "IX_FineDetails_LoanSlipDetailId_ActiveOverdue",
                schema: "billing",
                table: "FineDetails",
                column: "LoanSlipDetailId",
                unique: true,
                filter: "\"IsActive\" = true AND \"FineType\" = 'Overdue'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FineDetails",
                schema: "billing");

            migrationBuilder.DropIndex(
                name: "IX_Fines_LoanSlipDetailId_ActiveOverdue",
                schema: "billing",
                table: "Fines");

            migrationBuilder.DropColumn(
                name: "Notes",
                schema: "billing",
                table: "Fines");
        }
    }
}
