using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Library.Modules.Core.Circulation.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIncidentReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_LoanSlipDetails_Status",
                schema: "circulation",
                table: "LoanSlipDetails");

            migrationBuilder.CreateTable(
                name: "IncidentReports",
                schema: "circulation",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LoanSlipDetailId = table.Column<long>(type: "bigint", nullable: false),
                    ReporterAccountId = table.Column<int>(type: "integer", nullable: false),
                    IncidentType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    OccurredOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EvidenceUrls = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    LibrarianId = table.Column<int>(type: "integer", nullable: true),
                    RejectReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IncidentId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncidentReports", x => x.Id);
                    table.CheckConstraint("CK_IncidentReports_IncidentType", "\"IncidentType\" IN ('Lost', 'Damaged')");
                    table.CheckConstraint("CK_IncidentReports_Status", "\"Status\" IN ('Pending', 'Approved', 'Rejected')");
                    table.ForeignKey(
                        name: "FK_IncidentReports_LoanSlipDetails_LoanSlipDetailId",
                        column: x => x.LoanSlipDetailId,
                        principalSchema: "circulation",
                        principalTable: "LoanSlipDetails",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_LoanSlipDetails_Status",
                schema: "circulation",
                table: "LoanSlipDetails",
                sql: "\"Status\" IN ('Borrowing', 'Returned', 'Lost', 'Damaged', 'IncidentReported')");

            migrationBuilder.CreateIndex(
                name: "IX_IncidentReports_LoanSlipDetailId_Status",
                schema: "circulation",
                table: "IncidentReports",
                columns: new[] { "LoanSlipDetailId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IncidentReports",
                schema: "circulation");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LoanSlipDetails_Status",
                schema: "circulation",
                table: "LoanSlipDetails");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LoanSlipDetails_Status",
                schema: "circulation",
                table: "LoanSlipDetails",
                sql: "\"Status\" IN ('Borrowing', 'Returned', 'Lost', 'Damaged')");
        }
    }
}
