using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddMonthlyPeriodLocksAndLedgerEffectiveTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PhatSinhLuc",
                table: "SoPhatSinhs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "KyKhoas",
                columns: table => new
                {
                    KyId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    Thang = table.Column<DateTime>(type: "date", nullable: false),
                    NguoiKhoaId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    KhoaLuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LyDo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KyKhoas", x => x.KyId);
                    table.CheckConstraint("CK_KyKhoa_DauThang", "DAY([Thang]) = 1");
                    table.ForeignKey(
                        name: "FK_KyKhoas_AspNetUsers_NguoiKhoaId",
                        column: x => x.NguoiKhoaId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KyKhoas_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KyKhoas_LoId_Thang",
                table: "KyKhoas",
                columns: new[] { "LoId", "Thang" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KyKhoas_NguoiKhoaId",
                table: "KyKhoas",
                column: "NguoiKhoaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KyKhoas");

            migrationBuilder.DropColumn(
                name: "PhatSinhLuc",
                table: "SoPhatSinhs");
        }
    }
}
