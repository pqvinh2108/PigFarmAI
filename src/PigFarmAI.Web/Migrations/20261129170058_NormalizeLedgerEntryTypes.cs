using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeLedgerEntryTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ButToanGocs",
                columns: table => new
                {
                    ButToanId = table.Column<long>(type: "bigint", nullable: false),
                    ChiTietId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ButToanGocs", x => x.ButToanId);
                    table.ForeignKey(
                        name: "FK_ButToanGocs_ChiTietGhiNhans_ChiTietId",
                        column: x => x.ChiTietId,
                        principalTable: "ChiTietGhiNhans",
                        principalColumn: "ChiTietId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ButToanGocs_SoPhatSinhs_ButToanId",
                        column: x => x.ButToanId,
                        principalTable: "SoPhatSinhs",
                        principalColumn: "ButToanId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ButToanDaos",
                columns: table => new
                {
                    ButToanId = table.Column<long>(type: "bigint", nullable: false),
                    ButToanGocId = table.Column<long>(type: "bigint", nullable: false),
                    PhatSinhLuc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ButToanDaos", x => x.ButToanId);
                    table.ForeignKey(
                        name: "FK_ButToanDaos_ButToanGocs_ButToanGocId",
                        column: x => x.ButToanGocId,
                        principalTable: "ButToanGocs",
                        principalColumn: "ButToanId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ButToanDaos_SoPhatSinhs_ButToanId",
                        column: x => x.ButToanId,
                        principalTable: "SoPhatSinhs",
                        principalColumn: "ButToanId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                EXEC(N'
                    IF EXISTS (
                        SELECT 1 FROM dbo.SoPhatSinhs WITH (TABLOCKX, HOLDLOCK)
                        WHERE ChiTietNguonId IS NOT NULL AND PhatSinhLuc IS NOT NULL)
                        THROW 51005, N''Bút toán gốc có thời điểm phát sinh riêng. Cần đối chiếu dữ liệu trước khi chuyển.'', 1;

                    IF EXISTS (
                        SELECT 1 FROM dbo.SoPhatSinhs AS d
                        LEFT JOIN dbo.SoPhatSinhs AS g ON g.ButToanId = d.DaoButToanId
                        WHERE d.DaoButToanId IS NOT NULL AND g.ChiTietNguonId IS NULL)
                        THROW 51006, N''Bút toán đảo không trỏ đến một bút toán gốc.'', 1;

                    IF EXISTS (
                        SELECT DaoButToanId FROM dbo.SoPhatSinhs WHERE DaoButToanId IS NOT NULL
                        GROUP BY DaoButToanId HAVING COUNT(*) > 1)
                        THROW 51007, N''Một bút toán gốc có nhiều bút toán đảo. Cần đối chiếu trước khi chuyển.'', 1;

                    INSERT dbo.ButToanGocs (ButToanId, ChiTietId)
                    SELECT ButToanId, ChiTietNguonId FROM dbo.SoPhatSinhs WHERE ChiTietNguonId IS NOT NULL;

                    INSERT dbo.ButToanDaos (ButToanId, ButToanGocId, PhatSinhLuc)
                    SELECT ButToanId, DaoButToanId, PhatSinhLuc FROM dbo.SoPhatSinhs WHERE DaoButToanId IS NOT NULL;
                ');
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_SoPhatSinhs_ChiTietGhiNhans_ChiTietNguonId",
                table: "SoPhatSinhs");

            migrationBuilder.DropForeignKey(
                name: "FK_SoPhatSinhs_SoPhatSinhs_DaoButToanId",
                table: "SoPhatSinhs");

            migrationBuilder.DropIndex(
                name: "IX_SoPhatSinhs_ChiTietNguonId",
                table: "SoPhatSinhs");

            migrationBuilder.DropIndex(
                name: "IX_SoPhatSinhs_DaoButToanId",
                table: "SoPhatSinhs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SoPhatSinh_Nguon",
                table: "SoPhatSinhs");

            migrationBuilder.DropColumn(
                name: "ChiTietNguonId",
                table: "SoPhatSinhs");

            migrationBuilder.DropColumn(
                name: "DaoButToanId",
                table: "SoPhatSinhs");

            migrationBuilder.DropColumn(
                name: "PhatSinhLuc",
                table: "SoPhatSinhs");

            migrationBuilder.CreateIndex(
                name: "IX_ButToanDaos_ButToanGocId",
                table: "ButToanDaos",
                column: "ButToanGocId",
                unique: true,
                filter: "[ButToanGocId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ButToanGocs_ChiTietId",
                table: "ButToanGocs",
                column: "ChiTietId",
                unique: true,
                filter: "[ChiTietId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ChiTietNguonId",
                table: "SoPhatSinhs",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DaoButToanId",
                table: "SoPhatSinhs",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PhatSinhLuc",
                table: "SoPhatSinhs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                    UPDATE s SET ChiTietNguonId = g.ChiTietId, DaoButToanId = d.ButToanGocId,
                        PhatSinhLuc = d.PhatSinhLuc
                    FROM dbo.SoPhatSinhs AS s
                    LEFT JOIN dbo.ButToanGocs AS g ON g.ButToanId = s.ButToanId
                    LEFT JOIN dbo.ButToanDaos AS d ON d.ButToanId = s.ButToanId;
                ');
                """);
            migrationBuilder.DropTable(
                name: "ButToanDaos");

            migrationBuilder.DropTable(
                name: "ButToanGocs");

            migrationBuilder.CreateIndex(
                name: "IX_SoPhatSinhs_ChiTietNguonId",
                table: "SoPhatSinhs",
                column: "ChiTietNguonId",
                unique: true,
                filter: "[ChiTietNguonId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SoPhatSinhs_DaoButToanId",
                table: "SoPhatSinhs",
                column: "DaoButToanId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SoPhatSinh_Nguon",
                table: "SoPhatSinhs",
                sql: "([ChiTietNguonId] IS NOT NULL AND [DaoButToanId] IS NULL) OR ([ChiTietNguonId] IS NULL AND [DaoButToanId] IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_SoPhatSinhs_ChiTietGhiNhans_ChiTietNguonId",
                table: "SoPhatSinhs",
                column: "ChiTietNguonId",
                principalTable: "ChiTietGhiNhans",
                principalColumn: "ChiTietId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SoPhatSinhs_SoPhatSinhs_DaoButToanId",
                table: "SoPhatSinhs",
                column: "DaoButToanId",
                principalTable: "SoPhatSinhs",
                principalColumn: "ButToanId",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
