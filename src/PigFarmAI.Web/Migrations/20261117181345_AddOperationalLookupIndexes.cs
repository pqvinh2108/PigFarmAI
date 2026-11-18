using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationalLookupIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PhieuNghiepVus_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropIndex(
                name: "IX_PhanCongs_NguoiDungId",
                table: "PhanCongs");

            migrationBuilder.DropIndex(
                name: "IX_LichSuXuLys_PhieuId",
                table: "LichSuXuLys");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_LoId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVus",
                columns: new[] { "LoId", "TrangThai", "LoaiPhieu" });

            migrationBuilder.CreateIndex(
                name: "IX_PhanCongs_NguoiDungId_LoId_TuLuc_DenLuc",
                table: "PhanCongs",
                columns: new[] { "NguoiDungId", "LoId", "TuLuc", "DenLuc" });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuXuLys_PhieuId_ThoiDiem",
                table: "LichSuXuLys",
                columns: new[] { "PhieuId", "ThoiDiem" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietGhiNhans_LoaiGhiNhan_PhatSinhLuc_PhieuId",
                table: "ChiTietGhiNhans",
                columns: new[] { "LoaiGhiNhan", "PhatSinhLuc", "PhieuId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PhieuNghiepVus_LoId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVus");

            migrationBuilder.DropIndex(
                name: "IX_PhanCongs_NguoiDungId_LoId_TuLuc_DenLuc",
                table: "PhanCongs");

            migrationBuilder.DropIndex(
                name: "IX_LichSuXuLys_PhieuId_ThoiDiem",
                table: "LichSuXuLys");

            migrationBuilder.DropIndex(
                name: "IX_ChiTietGhiNhans_LoaiGhiNhan_PhatSinhLuc_PhieuId",
                table: "ChiTietGhiNhans");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_LoId",
                table: "PhieuNghiepVus",
                column: "LoId");

            migrationBuilder.CreateIndex(
                name: "IX_PhanCongs_NguoiDungId",
                table: "PhanCongs",
                column: "NguoiDungId");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuXuLys_PhieuId",
                table: "LichSuXuLys",
                column: "PhieuId");
        }
    }
}
