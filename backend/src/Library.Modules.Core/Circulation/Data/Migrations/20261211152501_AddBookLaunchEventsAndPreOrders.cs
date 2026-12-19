using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Library.Modules.Core.Circulation.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookLaunchEventsAndPreOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BookLaunchEvents",
                schema: "circulation",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    StartAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    EndAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ExpectedReleaseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    PublishedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookLaunchEvents", x => x.Id);
                    table.CheckConstraint("CK_BookLaunchEvents_Status", "\"Status\" IN ('Draft', 'Published', 'Closed', 'Cancelled')");
                    table.CheckConstraint("CK_BookLaunchEvents_TimeRange", "\"StartAt\" IS NULL OR \"EndAt\" IS NULL OR \"EndAt\" > \"StartAt\"");
                });

            migrationBuilder.CreateTable(
                name: "BookLaunchEventBooks",
                schema: "circulation",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EventId = table.Column<long>(type: "bigint", nullable: false),
                    BookId = table.Column<int>(type: "integer", nullable: false),
                    MaxPreOrders = table.Column<int>(type: "integer", nullable: false),
                    CurrentPreOrders = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookLaunchEventBooks", x => x.Id);
                    table.CheckConstraint("CK_BookLaunchEventBooks_CurrentPreOrders", "\"CurrentPreOrders\" >= 0 AND \"CurrentPreOrders\" <= \"MaxPreOrders\"");
                    table.CheckConstraint("CK_BookLaunchEventBooks_MaxPreOrders", "\"MaxPreOrders\" > 0");
                    table.ForeignKey(
                        name: "FK_BookLaunchEventBooks_BookLaunchEvents_EventId",
                        column: x => x.EventId,
                        principalSchema: "circulation",
                        principalTable: "BookLaunchEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PreOrders",
                schema: "circulation",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EventBookId = table.Column<long>(type: "bigint", nullable: false),
                    EventId = table.Column<long>(type: "bigint", nullable: false),
                    BookId = table.Column<int>(type: "integer", nullable: false),
                    AccountId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ConvertedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ReservationId = table.Column<long>(type: "bigint", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Waiting"),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PreOrders", x => x.Id);
                    table.CheckConstraint("CK_PreOrders_Status", "\"Status\" IN ('Waiting', 'Converted', 'Cancelled', 'Expired')");
                    table.ForeignKey(
                        name: "FK_PreOrders_BookLaunchEventBooks_EventBookId",
                        column: x => x.EventBookId,
                        principalSchema: "circulation",
                        principalTable: "BookLaunchEventBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookLaunchEventBooks_EventId_BookId",
                schema: "circulation",
                table: "BookLaunchEventBooks",
                columns: new[] { "EventId", "BookId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PreOrders_AccountId_BookId_Status",
                schema: "circulation",
                table: "PreOrders",
                columns: new[] { "AccountId", "BookId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PreOrders_EventBookId_Status_CreatedAt",
                schema: "circulation",
                table: "PreOrders",
                columns: new[] { "EventBookId", "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PreOrders",
                schema: "circulation");

            migrationBuilder.DropTable(
                name: "BookLaunchEventBooks",
                schema: "circulation");

            migrationBuilder.DropTable(
                name: "BookLaunchEvents",
                schema: "circulation");
        }
    }
}
