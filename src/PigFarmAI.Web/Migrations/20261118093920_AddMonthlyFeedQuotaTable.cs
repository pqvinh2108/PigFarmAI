using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddMonthlyFeedQuotaTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KeHoachCams",
                columns: table => new
                {
                    KeHoachId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    Thang = table.Column<DateTime>(type: "date", nullable: false),
                    QuotaKg = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: false),
                    NguoiCapNhatId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    NguoiCapNhatTen = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CapNhatLuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Week1Kg = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: true),
                    Week2Kg = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: true),
                    Week3Kg = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: true),
                    Week4Kg = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: true),
                    WeekBaselineStock = table.Column<int>(type: "int", nullable: true),
                    NguoiPhanChiaId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    NguoiPhanChiaTen = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PhanChiaLuc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KeHoachCams", x => x.KeHoachId);
                    table.CheckConstraint("CK_KeHoachCam_DauThang", "DAY([Thang]) = 1");
                    table.CheckConstraint("CK_KeHoachCam_QuotaDuong", "[QuotaKg] >= 0");
                    table.ForeignKey(
                        name: "FK_KeHoachCams_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KeHoachCams_LoId_Thang",
                table: "KeHoachCams",
                columns: new[] { "LoId", "Thang" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KeHoachCams");
        }
    }
}
