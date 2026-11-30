using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeAiHistorySources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NguonHoiDapAIs",
                columns: table => new
                {
                    LichSuId = table.Column<long>(type: "bigint", nullable: false),
                    ThuTu = table.Column<int>(type: "int", nullable: false),
                    LoId = table.Column<long>(type: "bigint", nullable: false),
                    MaLo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Ngay = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Nguon = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PhieuId = table.Column<long>(type: "bigint", nullable: true),
                    MaPhieu = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TrangThaiPhieu = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NhatKy = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NguonHoiDapAIs", x => new { x.LichSuId, x.ThuTu });
                    table.ForeignKey(
                        name: "FK_NguonHoiDapAIs_LichSuHoiDapAIs_LichSuId",
                        column: x => x.LichSuId,
                        principalTable: "LichSuHoiDapAIs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                EXEC(N'
                    IF EXISTS (
                        SELECT 1 FROM dbo.LichSuHoiDapAIs WITH (TABLOCKX, HOLDLOCK)
                        WHERE ISJSON(NguonJson) <> 1
                            OR LEFT(LTRIM(REPLACE(REPLACE(REPLACE(NguonJson, CHAR(9), N'' ''),
                                CHAR(10), N'' ''), CHAR(13), N'' '')), 1) <> N''['')
                        THROW 51004, N''Nguồn lịch sử AI phải là một mảng JSON hợp lệ.'', 1;

                    IF EXISTS (
                        SELECT 1 FROM dbo.LichSuHoiDapAIs AS h
                        CROSS APPLY OPENJSON(h.NguonJson) AS item
                        WHERE item.[type] <> 5)
                        THROW 51004, N''Mỗi nguồn lịch sử AI phải là một đối tượng JSON.'', 1;

                    IF EXISTS (
                        SELECT 1 FROM dbo.LichSuHoiDapAIs AS h
                        CROSS APPLY OPENJSON(h.NguonJson) AS item
                        CROSS APPLY OPENJSON(item.[value]) AS field
                        WHERE (field.[key] = N''LoId'' AND field.[type] <> 2)
                            OR (field.[key] = N''PhieuId'' AND field.[type] NOT IN (0, 2))
                            OR (field.[key] = N''MaPhieu'' AND field.[type] NOT IN (0, 1))
                            OR (field.[key] IN (N''MaLo'', N''Ngay'', N''Nguon'', N''TrangThaiPhieu'', N''NhatKy'')
                                AND field.[type] <> 1))
                        THROW 51004, N''Trường trong nguồn lịch sử AI có kiểu dữ liệu không hợp lệ.'', 1;

                    INSERT dbo.NguonHoiDapAIs
                        (LichSuId, ThuTu, LoId, MaLo, Ngay, Nguon, PhieuId, MaPhieu, TrangThaiPhieu, NhatKy)
                    SELECT h.Id, CONVERT(int, item.[key]), s.LoId, s.MaLo, s.Ngay, s.Nguon,
                        s.PhieuId, s.MaPhieu, s.TrangThaiPhieu, s.NhatKy
                    FROM dbo.LichSuHoiDapAIs AS h
                    CROSS APPLY OPENJSON(h.NguonJson) AS item
                    CROSS APPLY OPENJSON(item.[value]) WITH (
                        LoId bigint N''strict $.LoId'',
                        MaLo nvarchar(max) N''strict $.MaLo'',
                        Ngay datetime2 N''strict $.Ngay'',
                        Nguon nvarchar(max) N''strict $.Nguon'',
                        PhieuId bigint N''$.PhieuId'',
                        MaPhieu nvarchar(max) N''$.MaPhieu'',
                        TrangThaiPhieu nvarchar(max) N''strict $.TrangThaiPhieu'',
                        NhatKy nvarchar(max) N''strict $.NhatKy'') AS s;
                ');
                """);

            migrationBuilder.DropColumn(
                name: "NguonJson",
                table: "LichSuHoiDapAIs");

            migrationBuilder.CreateIndex(
                name: "IX_NguonHoiDapAIs_LoId_Ngay",
                table: "NguonHoiDapAIs",
                columns: new[] { "LoId", "Ngay" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NguonJson",
                table: "LichSuHoiDapAIs",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.Sql("""
                EXEC(N'
                    UPDATE h SET NguonJson = (
                        SELECT s.LoId, s.MaLo, s.Ngay, s.Nguon, s.PhieuId, s.MaPhieu, s.TrangThaiPhieu, s.NhatKy
                        FROM dbo.NguonHoiDapAIs AS s
                        WHERE s.LichSuId = h.Id
                        ORDER BY s.ThuTu
                        FOR JSON PATH, INCLUDE_NULL_VALUES
                    )
                    FROM dbo.LichSuHoiDapAIs AS h;
                ');
                """);

            migrationBuilder.DropTable(
                name: "NguonHoiDapAIs");
        }
    }
}
