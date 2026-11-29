using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class RenameAdminTelemetryTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_LoginAuditEvents",
                table: "LoginAuditEvents");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AiUsageEvents",
                table: "AiUsageEvents");

            migrationBuilder.RenameTable(
                name: "LoginAuditEvents",
                newName: "NhatKyDangNhaps");

            migrationBuilder.RenameTable(
                name: "AiUsageEvents",
                newName: "NhatKySuDungAIs");

            migrationBuilder.RenameIndex(
                name: "IX_LoginAuditEvents_UserId_Succeeded_OccurredUtc",
                table: "NhatKyDangNhaps",
                newName: "IX_NhatKyDangNhaps_UserId_Succeeded_OccurredUtc");

            migrationBuilder.RenameIndex(
                name: "IX_LoginAuditEvents_OccurredUtc_Id",
                table: "NhatKyDangNhaps",
                newName: "IX_NhatKyDangNhaps_OccurredUtc_Id");

            migrationBuilder.RenameIndex(
                name: "IX_AiUsageEvents_UserId_OccurredUtc",
                table: "NhatKySuDungAIs",
                newName: "IX_NhatKySuDungAIs_UserId_OccurredUtc");

            migrationBuilder.RenameIndex(
                name: "IX_AiUsageEvents_OccurredUtc_Id",
                table: "NhatKySuDungAIs",
                newName: "IX_NhatKySuDungAIs_OccurredUtc_Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKyDangNhaps",
                table: "NhatKyDangNhaps",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_NhatKySuDungAIs",
                table: "NhatKySuDungAIs",
                column: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKySuDungAIs",
                table: "NhatKySuDungAIs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_NhatKyDangNhaps",
                table: "NhatKyDangNhaps");

            migrationBuilder.RenameTable(
                name: "NhatKySuDungAIs",
                newName: "AiUsageEvents");

            migrationBuilder.RenameTable(
                name: "NhatKyDangNhaps",
                newName: "LoginAuditEvents");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKySuDungAIs_UserId_OccurredUtc",
                table: "AiUsageEvents",
                newName: "IX_AiUsageEvents_UserId_OccurredUtc");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKySuDungAIs_OccurredUtc_Id",
                table: "AiUsageEvents",
                newName: "IX_AiUsageEvents_OccurredUtc_Id");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyDangNhaps_UserId_Succeeded_OccurredUtc",
                table: "LoginAuditEvents",
                newName: "IX_LoginAuditEvents_UserId_Succeeded_OccurredUtc");

            migrationBuilder.RenameIndex(
                name: "IX_NhatKyDangNhaps_OccurredUtc_Id",
                table: "LoginAuditEvents",
                newName: "IX_LoginAuditEvents_OccurredUtc_Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AiUsageEvents",
                table: "AiUsageEvents",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LoginAuditEvents",
                table: "LoginAuditEvents",
                column: "Id");
        }
    }
}
