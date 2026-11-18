using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddStockCountReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DoiChieuLuc",
                table: "ChiTietGhiNhans",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SoSachTaiKiemDem",
                table: "ChiTietGhiNhans",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DoiChieuLuc",
                table: "ChiTietGhiNhans");

            migrationBuilder.DropColumn(
                name: "SoSachTaiKiemDem",
                table: "ChiTietGhiNhans");
        }
    }
}
