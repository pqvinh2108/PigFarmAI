using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddModule2_PhieuNhatKySoPhatSinh : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NhatKyNgays",
                columns: table => new
                {
                    NhatKyId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    Ngay = table.Column<DateTime>(type: "date", nullable: false),
                    DaKiemTraCam = table.Column<bool>(type: "bit", nullable: false),
                    DaKiemTraChet = table.Column<bool>(type: "bit", nullable: false),
                    DaKiemTraQuanSat = table.Column<bool>(type: "bit", nullable: false),
                    NguoiChotId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ChotLuc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GhiChu = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NhatKyNgays", x => x.NhatKyId);
                    table.ForeignKey(
                        name: "FK_NhatKyNgays_AspNetUsers_NguoiChotId",
                        column: x => x.NguoiChotId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NhatKyNgays_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PhieuNghiepVus",
                columns: table => new
                {
                    PhieuId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhieu = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    NguoiLapId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DotNhapId = table.Column<long>(type: "bigint", nullable: true),
                    NguoiXacNhanId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    XacNhanLuc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LoaiPhieu = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TaoLuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TrangThai = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    GhiChu = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BenNhan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SoChungTu = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DuKienLuc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ThoiDiemThucHien = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PhuongPhap = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    MaNguonNgoai = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SucChuaTaiMo = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhieuNghiepVus", x => x.PhieuId);
                    table.ForeignKey(
                        name: "FK_PhieuNghiepVus_AspNetUsers_NguoiLapId",
                        column: x => x.NguoiLapId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhieuNghiepVus_AspNetUsers_NguoiXacNhanId",
                        column: x => x.NguoiXacNhanId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhieuNghiepVus_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChiTietGhiNhans",
                columns: table => new
                {
                    ChiTietId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PhieuId = table.Column<long>(type: "bigint", nullable: false),
                    STT = table.Column<int>(type: "int", nullable: false),
                    LoaiGhiNhan = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PhatSinhLuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SoCon = table.Column<int>(type: "int", nullable: true),
                    SoKg = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: true),
                    NoiDung = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietGhiNhans", x => x.ChiTietId);
                    table.ForeignKey(
                        name: "FK_ChiTietGhiNhans_PhieuNghiepVus_PhieuId",
                        column: x => x.PhieuId,
                        principalTable: "PhieuNghiepVus",
                        principalColumn: "PhieuId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SoPhatSinhs",
                columns: table => new
                {
                    ButToanId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ChiTietNguonId = table.Column<long>(type: "bigint", nullable: true),
                    DaoButToanId = table.Column<long>(type: "bigint", nullable: true),
                    PhieuCanCuId = table.Column<long>(type: "bigint", nullable: false),
                    GhiSoLuc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SoPhatSinhs", x => x.ButToanId);
                    table.CheckConstraint("CK_SoPhatSinh_Nguon", "([ChiTietNguonId] IS NOT NULL AND [DaoButToanId] IS NULL) OR ([ChiTietNguonId] IS NULL AND [DaoButToanId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_SoPhatSinhs_ChiTietGhiNhans_ChiTietNguonId",
                        column: x => x.ChiTietNguonId,
                        principalTable: "ChiTietGhiNhans",
                        principalColumn: "ChiTietId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SoPhatSinhs_PhieuNghiepVus_PhieuCanCuId",
                        column: x => x.PhieuCanCuId,
                        principalTable: "PhieuNghiepVus",
                        principalColumn: "PhieuId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SoPhatSinhs_SoPhatSinhs_DaoButToanId",
                        column: x => x.DaoButToanId,
                        principalTable: "SoPhatSinhs",
                        principalColumn: "ButToanId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietGhiNhans_PhieuId_STT",
                table: "ChiTietGhiNhans",
                columns: new[] { "PhieuId", "STT" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyNgays_LoId_Ngay",
                table: "NhatKyNgays",
                columns: new[] { "LoId", "Ngay" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyNgays_NguoiChotId",
                table: "NhatKyNgays",
                column: "NguoiChotId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_LoId",
                table: "PhieuNghiepVus",
                column: "LoId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_MaPhieu",
                table: "PhieuNghiepVus",
                column: "MaPhieu",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_NguoiLapId",
                table: "PhieuNghiepVus",
                column: "NguoiLapId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_NguoiXacNhanId",
                table: "PhieuNghiepVus",
                column: "NguoiXacNhanId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_RequestKey",
                table: "PhieuNghiepVus",
                column: "RequestKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SoPhatSinhs_ChiTietNguonId",
                table: "SoPhatSinhs",
                column: "ChiTietNguonId",
                unique: true,
                filter: "[ChiTietNguonId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SoPhatSinhs_DaoButToanId",
                table: "SoPhatSinhs",
                column: "DaoButToanId");

            migrationBuilder.CreateIndex(
                name: "IX_SoPhatSinhs_PhieuCanCuId",
                table: "SoPhatSinhs",
                column: "PhieuCanCuId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NhatKyNgays");

            migrationBuilder.DropTable(
                name: "SoPhatSinhs");

            migrationBuilder.DropTable(
                name: "ChiTietGhiNhans");

            migrationBuilder.DropTable(
                name: "PhieuNghiepVus");
        }
    }
}
