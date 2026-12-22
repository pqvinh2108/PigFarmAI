using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeExpenseAmounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "SoTienNhap",
                table: "KhoanChiPhiLos",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE KhoanChiPhiLos SET SoTienNhap = ThanhTien WHERE LoaiChiPhi <> N'CAM';
                IF EXISTS (SELECT 1 FROM KhoanChiPhiLos WHERE ThanhTien <> CONVERT(decimal(18,0), CASE WHEN [LoaiChiPhi] = N'CAM' THEN ROUND([SoLuongBao] * [DonGia], 0) - CASE WHEN ([SoLuongBao] * [DonGia]) % 2 = 0.50 THEN 1 ELSE 0 END ELSE [SoTienNhap] END))
                    THROW 51000, 'Expense amount mismatch. Review legacy feed expenses before migration.', 1;
                """);

            migrationBuilder.AlterColumn<decimal>(
                name: "ThanhTien",
                table: "KhoanChiPhiLos",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                computedColumnSql: "CONVERT(decimal(18,0), CASE WHEN [LoaiChiPhi] = N'CAM' THEN ROUND([SoLuongBao] * [DonGia], 0) - CASE WHEN ([SoLuongBao] * [DonGia]) % 2 = 0.50 THEN 1 ELSE 0 END ELSE [SoTienNhap] END)",
                stored: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,0)",
                oldPrecision: 18);

            migrationBuilder.AddCheckConstraint(
                name: "CK_KhoanChiPhiLos_SoTien",
                table: "KhoanChiPhiLos",
                sql: "([LoaiChiPhi] = N'CAM' AND [SoLuongBao] IS NOT NULL AND [SoLuongBao] > 0 AND [DonGia] IS NOT NULL AND [DonGia] > 0 AND [SoTienNhap] IS NULL) OR ([LoaiChiPhi] <> N'CAM' AND [SoLuongBao] IS NULL AND [KgMoiBao] IS NULL AND [DonGia] IS NULL AND [SoTienNhap] IS NOT NULL AND [SoTienNhap] > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_KhoanChiPhiLos_SoTien",
                table: "KhoanChiPhiLos");

            migrationBuilder.Sql("UPDATE KhoanChiPhiLos SET SoTienNhap = ThanhTien WHERE LoaiChiPhi = N'CAM';");
            migrationBuilder.DropColumn(name: "ThanhTien", table: "KhoanChiPhiLos");
            migrationBuilder.Sql("ALTER TABLE KhoanChiPhiLos ALTER COLUMN SoTienNhap decimal(18,0) NOT NULL;");
            migrationBuilder.RenameColumn(name: "SoTienNhap", table: "KhoanChiPhiLos", newName: "ThanhTien");
        }
    }
}
