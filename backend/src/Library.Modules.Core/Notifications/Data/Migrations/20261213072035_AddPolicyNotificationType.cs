using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Library.Modules.Core.Notifications.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPolicyNotificationType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_NotificationType",
                schema: "notifications",
                table: "Notifications");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_NotificationType",
                schema: "notifications",
                table: "Notifications",
                sql: "\"NotificationType\" IN ('Reserve', 'Borrow', 'Return', 'Fine', 'System', 'Policy')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_NotificationType",
                schema: "notifications",
                table: "Notifications");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_NotificationType",
                schema: "notifications",
                table: "Notifications",
                sql: "\"NotificationType\" IN ('Reserve', 'Borrow', 'Return', 'Fine', 'System')");
        }
    }
}

