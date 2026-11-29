using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddAiConversationHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LichSuHoiDapAIs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NguoiDungId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PhamVi = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    LoId = table.Column<long>(type: "bigint", nullable: true),
                    KhoaQuyen = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CauHoi = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TraLoi = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NguonJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TaoLuc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LichSuHoiDapAIs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LichSuHoiDapAIs_AspNetUsers_NguoiDungId",
                        column: x => x.NguoiDungId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuHoiDapAIs_NguoiDungId_PhamVi_LoId_KhoaQuyen_Id",
                table: "LichSuHoiDapAIs",
                columns: new[] { "NguoiDungId", "PhamVi", "LoId", "KhoaQuyen", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LichSuHoiDapAIs");
        }
    }
}
