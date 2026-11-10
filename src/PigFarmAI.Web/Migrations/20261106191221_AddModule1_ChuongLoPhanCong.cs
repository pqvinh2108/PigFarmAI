using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddModule1_ChuongLoPhanCong : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DangHoatDong",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "HoTen",
                table: "AspNetUsers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "Chuongs",
                columns: table => new
                {
                    ChuongId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaChuong = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TenChuong = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    SucChua = table.Column<int>(type: "int", nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chuongs", x => x.ChuongId);
                    table.CheckConstraint("CK_Chuong_SucChua", "[SucChua] > 0");
                });

            migrationBuilder.CreateTable(
                name: "LoNuois",
                columns: table => new
                {
                    LoId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ChuongId = table.Column<long>(type: "bigint", nullable: false),
                    MaLo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    GhiChu = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoNuois", x => x.LoId);
                    table.ForeignKey(
                        name: "FK_LoNuois_Chuongs_ChuongId",
                        column: x => x.ChuongId,
                        principalTable: "Chuongs",
                        principalColumn: "ChuongId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PhanCongs",
                columns: table => new
                {
                    PhanCongId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    NguoiDungId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    TuLuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DenLuc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    GhiChu = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhanCongs", x => x.PhanCongId);
                    table.CheckConstraint("CK_PhanCong_ThoiGian", "[DenLuc] IS NULL OR [DenLuc] > [TuLuc]");
                    table.ForeignKey(
                        name: "FK_PhanCongs_AspNetUsers_NguoiDungId",
                        column: x => x.NguoiDungId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhanCongs_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chuongs_MaChuong",
                table: "Chuongs",
                column: "MaChuong",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoNuois_ChuongId",
                table: "LoNuois",
                column: "ChuongId");

            migrationBuilder.CreateIndex(
                name: "IX_LoNuois_MaLo",
                table: "LoNuois",
                column: "MaLo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhanCongs_LoId",
                table: "PhanCongs",
                column: "LoId");

            migrationBuilder.CreateIndex(
                name: "IX_PhanCongs_NguoiDungId",
                table: "PhanCongs",
                column: "NguoiDungId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PhanCongs");

            migrationBuilder.DropTable(
                name: "LoNuois");

            migrationBuilder.DropTable(
                name: "Chuongs");

            migrationBuilder.DropColumn(
                name: "DangHoatDong",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "HoTen",
                table: "AspNetUsers");
        }
    }
}
