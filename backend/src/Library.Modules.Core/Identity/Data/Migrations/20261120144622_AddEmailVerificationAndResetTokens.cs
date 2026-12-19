using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Library.Modules.Core.Identity.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailVerificationAndResetTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No-op: Schema trên PostgreSQL đã sử dụng system column xmin (uint RowVersion),
            // timestamp without time zone (EnableLegacyTimestampBehavior=true) và
            // CHECK constraint ("ExpiresAt" > "LoggedInAt") từ các migration trước.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
