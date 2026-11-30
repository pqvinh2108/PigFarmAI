using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class ClarifyAiSourceSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "TrangThaiPhieu",
                table: "NguonHoiDapAIs",
                newName: "TrangThaiPhieuKhiTraLoi");

            migrationBuilder.RenameColumn(
                name: "NhatKy",
                table: "NguonHoiDapAIs",
                newName: "TrangThaiNhatKyKhiTraLoi");

            migrationBuilder.RenameColumn(
                name: "MaPhieu",
                table: "NguonHoiDapAIs",
                newName: "MaPhieuKhiTraLoi");

            migrationBuilder.RenameColumn(
                name: "MaLo",
                table: "NguonHoiDapAIs",
                newName: "MaLoKhiTraLoi");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "TrangThaiPhieuKhiTraLoi",
                table: "NguonHoiDapAIs",
                newName: "TrangThaiPhieu");

            migrationBuilder.RenameColumn(
                name: "TrangThaiNhatKyKhiTraLoi",
                table: "NguonHoiDapAIs",
                newName: "NhatKy");

            migrationBuilder.RenameColumn(
                name: "MaPhieuKhiTraLoi",
                table: "NguonHoiDapAIs",
                newName: "MaPhieu");

            migrationBuilder.RenameColumn(
                name: "MaLoKhiTraLoi",
                table: "NguonHoiDapAIs",
                newName: "MaLo");
        }
    }
}
