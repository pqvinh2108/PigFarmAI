using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class AllowMultipleBarnsPerBatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LoNuois_Chuongs_ChuongId",
                table: "LoNuois");

            migrationBuilder.DropIndex(
                name: "IX_LoNuois_ChuongId",
                table: "LoNuois");

            migrationBuilder.CreateTable(
                name: "LoNuoiChuongs",
                columns: table => new
                {
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    ChuongId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoNuoiChuongs", x => new { x.LoId, x.ChuongId });
                    table.ForeignKey(
                        name: "FK_LoNuoiChuongs_Chuongs_ChuongId",
                        column: x => x.ChuongId,
                        principalTable: "Chuongs",
                        principalColumn: "ChuongId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoNuoiChuongs_LoNuois_LoId",
                        column: x => x.LoId,
                        principalTable: "LoNuois",
                        principalColumn: "LoId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                EXEC(N'INSERT INTO dbo.LoNuoiChuongs (LoId, ChuongId) SELECT LoId, ChuongId FROM dbo.LoNuois;');
                """);

            migrationBuilder.DropColumn(
                name: "ChuongId",
                table: "LoNuois");

            migrationBuilder.CreateIndex(
                name: "IX_LoNuoiChuongs_ChuongId",
                table: "LoNuoiChuongs",
                column: "ChuongId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT l.LoId
                    FROM dbo.LoNuois l
                    LEFT JOIN dbo.LoNuoiChuongs lc ON lc.LoId = l.LoId
                    GROUP BY l.LoId
                    HAVING COUNT(lc.ChuongId) <> 1
                )
                    THROW 50001, 'Cannot roll back: every batch must have exactly one barn.', 1;
                """);

            migrationBuilder.AddColumn<long>(
                name: "ChuongId",
                table: "LoNuois",
                type: "bigint",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE l SET ChuongId = lc.ChuongId
                FROM dbo.LoNuois l
                JOIN dbo.LoNuoiChuongs lc ON lc.LoId = l.LoId;
                """);

            migrationBuilder.AlterColumn<long>(
                name: "ChuongId",
                table: "LoNuois",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.DropTable(name: "LoNuoiChuongs");

            migrationBuilder.CreateIndex(
                name: "IX_LoNuois_ChuongId",
                table: "LoNuois",
                column: "ChuongId");

            migrationBuilder.AddForeignKey(
                name: "FK_LoNuois_Chuongs_ChuongId",
                table: "LoNuois",
                column: "ChuongId",
                principalTable: "Chuongs",
                principalColumn: "ChuongId",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
