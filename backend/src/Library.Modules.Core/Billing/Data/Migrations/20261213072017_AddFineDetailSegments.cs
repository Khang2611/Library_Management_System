using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Library.Modules.Core.Billing.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFineDetailSegments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FineDetailSegments",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FineDetailId = table.Column<long>(type: "bigint", nullable: false),
                    FromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ToDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Days = table.Column<int>(type: "integer", nullable: false),
                    DailyRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PolicyVersionNumber = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FineDetailSegments", x => x.Id);
                    table.CheckConstraint("CK_FineDetailSegments_Amount", "\"Amount\" >= 0");
                    table.CheckConstraint("CK_FineDetailSegments_DailyRate", "\"DailyRate\" > 0");
                    table.CheckConstraint("CK_FineDetailSegments_Days", "\"Days\" > 0");
                    table.ForeignKey(
                        name: "FK_FineDetailSegments_FineDetails_FineDetailId",
                        column: x => x.FineDetailId,
                        principalSchema: "billing",
                        principalTable: "FineDetails",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FineDetailSegments_FineDetailId",
                schema: "billing",
                table: "FineDetailSegments",
                column: "FineDetailId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FineDetailSegments",
                schema: "billing");
        }
    }
}
