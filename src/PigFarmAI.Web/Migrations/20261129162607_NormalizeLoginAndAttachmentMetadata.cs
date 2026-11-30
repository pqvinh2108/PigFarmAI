using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeLoginAndAttachmentMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep both tables stable until the schema change commits.
            migrationBuilder.Sql("""
                EXEC(N'
                    IF EXISTS (SELECT 1 FROM [dbo].[NhatKyDangNhaps] WITH (TABLOCKX, HOLDLOCK)
                               WHERE [Succeeded] <> CASE WHEN [Result] = N''SUCCESS'' THEN 1 ELSE 0 END)
                        THROW 51001, N''Có bản ghi đăng nhập không khớp giữa Succeeded và Result.'', 1;
                    IF EXISTS (SELECT 1 FROM [dbo].[TepDinhKems] WITH (TABLOCKX, HOLDLOCK)
                               WHERE [KichThuoc] <> DATALENGTH([NoiDung]))
                        THROW 51002, N''Có chứng từ có kích thước không khớp với nội dung.'', 1;
                ');
                """);
            migrationBuilder.DropIndex(
                name: "IX_NhatKyDangNhaps_UserId_Succeeded_OccurredUtc",
                table: "NhatKyDangNhaps");

            migrationBuilder.DropColumn(
                name: "KichThuoc",
                table: "TepDinhKems");

            migrationBuilder.DropColumn(
                name: "Succeeded",
                table: "NhatKyDangNhaps");

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyDangNhaps_UserId_Result_OccurredUtc",
                table: "NhatKyDangNhaps",
                columns: new[] { "UserId", "Result", "OccurredUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NhatKyDangNhaps_UserId_Result_OccurredUtc",
                table: "NhatKyDangNhaps");

            migrationBuilder.AddColumn<long>(
                name: "KichThuoc",
                table: "TepDinhKems",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<bool>(
                name: "Succeeded",
                table: "NhatKyDangNhaps",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE [dbo].[TepDinhKems] SET [KichThuoc] = DATALENGTH([NoiDung]);
                UPDATE [dbo].[NhatKyDangNhaps] SET [Succeeded] = CASE WHEN [Result] = N'SUCCESS' THEN 1 ELSE 0 END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyDangNhaps_UserId_Succeeded_OccurredUtc",
                table: "NhatKyDangNhaps",
                columns: new[] { "UserId", "Succeeded", "OccurredUtc" });
        }
    }
}
