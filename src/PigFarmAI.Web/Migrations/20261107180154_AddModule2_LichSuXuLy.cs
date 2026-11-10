using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddModule2_LichSuXuLy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LichSuXuLys",
                columns: table => new
                {
                    LichSuId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NguoiDungId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PhieuId = table.Column<long>(type: "bigint", nullable: true),
                    ThoiDiem = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HanhDong = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TruocJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SauJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LichSuXuLys", x => x.LichSuId);
                    table.ForeignKey(
                        name: "FK_LichSuXuLys_AspNetUsers_NguoiDungId",
                        column: x => x.NguoiDungId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LichSuXuLys_PhieuNghiepVus_PhieuId",
                        column: x => x.PhieuId,
                        principalTable: "PhieuNghiepVus",
                        principalColumn: "PhieuId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuXuLys_NguoiDungId",
                table: "LichSuXuLys",
                column: "NguoiDungId");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuXuLys_PhieuId",
                table: "LichSuXuLys",
                column: "PhieuId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LichSuXuLys");
        }
    }
}
