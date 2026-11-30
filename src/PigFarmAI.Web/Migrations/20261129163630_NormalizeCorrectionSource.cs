using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeCorrectionSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PhieuGocId",
                table: "PhieuNghiepVus",
                type: "bigint",
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                    UPDATE correction WITH (TABLOCKX, HOLDLOCK)
                    SET [PhieuGocId] = source.[PhieuId]
                    FROM [dbo].[PhieuNghiepVus] AS correction
                    INNER JOIN [dbo].[PhieuNghiepVus] AS source
                        ON source.[PhieuId] = TRY_CONVERT(bigint, SUBSTRING(correction.[MaNguonNgoai], 17, 200))
                        AND source.[LoId] = correction.[LoId]
                        AND source.[PhieuId] <> correction.[PhieuId]
                    WHERE correction.[LoaiPhieu] = N''DIEU_CHINH''
                        AND LEFT(correction.[MaNguonNgoai], 16) = N''DIEUCHINH_PHIEU:'';

                    IF EXISTS (
                        SELECT 1 FROM [dbo].[PhieuNghiepVus]
                        WHERE [LoaiPhieu] = N''DIEU_CHINH'' AND [PhieuGocId] IS NULL)
                        THROW 51003, N''Có phiếu điều chỉnh không xác định được phiếu gốc hợp lệ trong cùng lô.'', 1;

                    UPDATE [dbo].[PhieuNghiepVus]
                    SET [MaNguonNgoai] = NULL
                    WHERE [LoaiPhieu] = N''DIEU_CHINH'';
                ');
                """);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_PhieuNghiepVus_PhieuId_LoId",
                table: "PhieuNghiepVus",
                columns: new[] { "PhieuId", "LoId" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus",
                columns: new[] { "PhieuGocId", "LoId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNghiepVu_PhieuGoc",
                table: "PhieuNghiepVus",
                sql: "([LoaiPhieu] = N'DIEU_CHINH' AND [PhieuGocId] IS NOT NULL AND [PhieuGocId] <> [PhieuId]) OR ([LoaiPhieu] <> N'DIEU_CHINH' AND [PhieuGocId] IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVus_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus",
                columns: new[] { "PhieuGocId", "LoId" },
                principalTable: "PhieuNghiepVus",
                principalColumns: new[] { "PhieuId", "LoId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVus_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_PhieuNghiepVus_PhieuId_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropIndex(
                name: "IX_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNghiepVu_PhieuGoc",
                table: "PhieuNghiepVus");

            migrationBuilder.Sql("""
                EXEC(N'
                    UPDATE [dbo].[PhieuNghiepVus]
                    SET [MaNguonNgoai] = CONCAT(N''DIEUCHINH_PHIEU:'', [PhieuGocId])
                    WHERE [LoaiPhieu] = N''DIEU_CHINH'';
                ');
                """);

            migrationBuilder.DropColumn(
                name: "PhieuGocId",
                table: "PhieuNghiepVus");
        }
    }
}
