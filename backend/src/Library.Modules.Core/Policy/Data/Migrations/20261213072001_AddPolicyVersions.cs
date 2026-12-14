using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Library.Modules.Core.Policy.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPolicyVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "policy");

            migrationBuilder.CreateTable(
                name: "PolicyVersions",
                schema: "policy",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    MaxActiveLoans = table.Column<int>(type: "integer", nullable: false),
                    MaxRenewals = table.Column<int>(type: "integer", nullable: false),
                    RenewalExtensionDays = table.Column<int>(type: "integer", nullable: false),
                    StandardLoanDays = table.Column<int>(type: "integer", nullable: false),
                    MaxActiveReservations = table.Column<int>(type: "integer", nullable: false),
                    ReservationHoldHours = table.Column<int>(type: "integer", nullable: false),
                    ReservationHandoverHoldHours = table.Column<int>(type: "integer", nullable: false),
                    FineDailyRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FineCapMultiplier = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FinePaymentDueDays = table.Column<int>(type: "integer", nullable: false),
                    FineGraceDays = table.Column<int>(type: "integer", nullable: false),
                    DueSoonRemindDays = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UpdatedBy = table.Column<int>(type: "integer", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    AppliedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    AppliedNotifiedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PolicyVersions", x => x.Id);
                    table.CheckConstraint("CK_PolicyVersions_DueSoonRemindDays", "\"DueSoonRemindDays\" BETWEEN 1 AND 14");
                    table.CheckConstraint("CK_PolicyVersions_FineCapMultiplier", "\"FineCapMultiplier\" >= 1.0 AND \"FineCapMultiplier\" <= 5.0");
                    table.CheckConstraint("CK_PolicyVersions_FineDailyRate", "\"FineDailyRate\" > 0 AND \"FineDailyRate\" <= 1000000");
                    table.CheckConstraint("CK_PolicyVersions_FineGraceDays", "\"FineGraceDays\" BETWEEN 0 AND 30");
                    table.CheckConstraint("CK_PolicyVersions_FinePaymentDueDays", "\"FinePaymentDueDays\" BETWEEN 1 AND 60");
                    table.CheckConstraint("CK_PolicyVersions_MaxActiveLoans", "\"MaxActiveLoans\" BETWEEN 1 AND 20");
                    table.CheckConstraint("CK_PolicyVersions_MaxActiveReservations", "\"MaxActiveReservations\" BETWEEN 1 AND 20");
                    table.CheckConstraint("CK_PolicyVersions_MaxRenewals", "\"MaxRenewals\" BETWEEN 0 AND 10");
                    table.CheckConstraint("CK_PolicyVersions_RenewalExtensionDays", "\"RenewalExtensionDays\" BETWEEN 1 AND 60");
                    table.CheckConstraint("CK_PolicyVersions_ReservationHandoverHoldHours", "\"ReservationHandoverHoldHours\" BETWEEN 1 AND 336");
                    table.CheckConstraint("CK_PolicyVersions_ReservationHoldHours", "\"ReservationHoldHours\" BETWEEN 1 AND 168");
                    table.CheckConstraint("CK_PolicyVersions_StandardLoanDays", "\"StandardLoanDays\" BETWEEN 1 AND 90");
                    table.CheckConstraint("CK_PolicyVersions_Status", "\"Status\" IN ('Draft', 'Scheduled', 'Cancelled')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_PolicyVersions_EffectiveFrom_Scheduled",
                schema: "policy",
                table: "PolicyVersions",
                column: "EffectiveFrom",
                unique: true,
                filter: "\"Status\" = 'Scheduled'");

            migrationBuilder.CreateIndex(
                name: "IX_PolicyVersions_VersionNumber",
                schema: "policy",
                table: "PolicyVersions",
                column: "VersionNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PolicyVersions",
                schema: "policy");
        }
    }
}
