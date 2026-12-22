using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddBatchProfitLossTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HoSoTaiChinhLos",
                columns: table => new
                {
                    HoSoId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    TienGiong = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    DonGiaBanKg = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    SoKgBanTuyChon = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    TienBanHeo = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    GhiChu = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    NguoiCapNhatId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CapNhatLuc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HoSoTaiChinhLos", x => x.HoSoId);
                    table.ForeignKey(
                        name: "FK_HoSoTaiChinhLos_AspNetUsers_NguoiCapNhatId",
                        column: x => x.NguoiCapNhatId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HoSoTaiChinhLos_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "KhoanChiPhiLos",
                columns: table => new
                {
                    ChiPhiId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    LoaiChiPhi = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NgayPhatSinh = table.Column<DateTime>(type: "date", nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SoLuongBao = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    KgMoiBao = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    DonGia = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true),
                    ThanhTien = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    GhiChu = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NguoiTaoId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TaoLuc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KhoanChiPhiLos", x => x.ChiPhiId);
                    table.ForeignKey(
                        name: "FK_KhoanChiPhiLos_AspNetUsers_NguoiTaoId",
                        column: x => x.NguoiTaoId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KhoanChiPhiLos_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HoSoTaiChinhLos_LoId",
                table: "HoSoTaiChinhLos",
                column: "LoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HoSoTaiChinhLos_NguoiCapNhatId",
                table: "HoSoTaiChinhLos",
                column: "NguoiCapNhatId");

            migrationBuilder.CreateIndex(
                name: "IX_KhoanChiPhiLos_LoId_LoaiChiPhi_NgayPhatSinh",
                table: "KhoanChiPhiLos",
                columns: new[] { "LoId", "LoaiChiPhi", "NgayPhatSinh" });

            migrationBuilder.CreateIndex(
                name: "IX_KhoanChiPhiLos_NguoiTaoId",
                table: "KhoanChiPhiLos",
                column: "NguoiTaoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HoSoTaiChinhLos");

            migrationBuilder.DropTable(
                name: "KhoanChiPhiLos");
        }
    }
}
