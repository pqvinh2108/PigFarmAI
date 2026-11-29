using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddTicketAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TepDinhKems",
                columns: table => new
                {
                    TepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PhieuId = table.Column<long>(type: "bigint", nullable: false),
                    TenTep = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    KichThuoc = table.Column<long>(type: "bigint", nullable: false),
                    TaiLenLuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NoiDung = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TepDinhKems", x => x.TepId);
                    table.ForeignKey(
                        name: "FK_TepDinhKems_PhieuNghiepVus_PhieuId",
                        column: x => x.PhieuId,
                        principalTable: "PhieuNghiepVus",
                        principalColumn: "PhieuId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TepDinhKems_PhieuId",
                table: "TepDinhKems",
                column: "PhieuId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TepDinhKems");
        }
    }
}
