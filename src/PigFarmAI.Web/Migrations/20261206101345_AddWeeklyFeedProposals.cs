using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklyFeedProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeXuatCamTuans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    Thang = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Tuan = table.Column<int>(type: "int", nullable: false),
                    SoKg = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: false),
                    SoKgDuyet = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: true),
                    LyDo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    NguoiGuiId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    NguoiXetId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    GuiLuc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    XetLuc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DaDuyet = table.Column<bool>(type: "bit", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeXuatCamTuans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeXuatCamTuans_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeXuatCamTuans_LoId",
                table: "DeXuatCamTuans",
                column: "LoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeXuatCamTuans");
        }
    }
}
