using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeCorrectionLot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVus_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_PhieuNghiepVus_PhieuId_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropIndex(
                name: "IX_PhieuNghiepVus_LoId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVus");

            migrationBuilder.DropIndex(
                name: "IX_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNghiepVu_PhieuGoc",
                table: "PhieuNghiepVus");

            migrationBuilder.AddColumn<long>(
                name: "LoGocId",
                table: "PhieuNghiepVus",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PhieuDieuChinhs",
                columns: table => new
                {
                    PhieuId = table.Column<long>(type: "bigint", nullable: false),
                    PhieuGocId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhieuDieuChinhs", x => x.PhieuId);
                    table.CheckConstraint("CK_PhieuDieuChinh_ThuTu", "[PhieuGocId] < [PhieuId]");
                    table.ForeignKey(
                        name: "FK_PhieuDieuChinhs_PhieuNghiepVus_PhieuGocId",
                        column: x => x.PhieuGocId,
                        principalTable: "PhieuNghiepVus",
                        principalColumn: "PhieuId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhieuDieuChinhs_PhieuNghiepVus_PhieuId",
                        column: x => x.PhieuId,
                        principalTable: "PhieuNghiepVus",
                        principalColumn: "PhieuId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                EXEC(N'
                    IF EXISTS (
                        SELECT 1 FROM dbo.PhieuNghiepVus WITH (TABLOCKX, HOLDLOCK)
                        WHERE PhieuGocId >= PhieuId)
                        THROW 51008, N''Phiếu điều chỉnh cũ có liên kết không theo thứ tự tạo phiếu.'', 1;

                    UPDATE dbo.PhieuNghiepVus SET LoGocId = LoId WHERE PhieuGocId IS NULL;

                    INSERT dbo.PhieuDieuChinhs (PhieuId, PhieuGocId)
                    SELECT PhieuId, PhieuGocId FROM dbo.PhieuNghiepVus WHERE PhieuGocId IS NOT NULL;
                ');
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                    CREATE FUNCTION dbo.LoCuaPhieuGoc(@PhieuId bigint)
                    RETURNS bigint
                    AS
                    BEGIN
                        DECLARE @LoId bigint, @PhieuTiepTheo bigint;
                        WHILE @PhieuId IS NOT NULL
                        BEGIN
                            SET @PhieuTiepTheo = NULL;
                            SELECT @LoId = p.LoGocId, @PhieuTiepTheo = d.PhieuGocId
                            FROM dbo.PhieuNghiepVus AS p
                            LEFT JOIN dbo.PhieuDieuChinhs AS d ON d.PhieuId = p.PhieuId
                            WHERE p.PhieuId = @PhieuId;
                            IF @LoId IS NOT NULL RETURN @LoId;
                            SET @PhieuId = @PhieuTiepTheo;
                        END;
                        RETURN NULL;
                    END;
                ');
                EXEC(N'
                    IF EXISTS (
                        SELECT 1 FROM dbo.PhieuNghiepVus AS p
                        WHERE p.PhieuGocId IS NOT NULL
                            AND ISNULL(dbo.LoCuaPhieuGoc(p.PhieuId), -1) <> p.LoId)
                        THROW 51009, N''Mã lô suy ra từ phiếu gốc khác dữ liệu cũ.'', 1;
                ');
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVus_LoNuois_LoId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropColumn(name: "LoId", table: "PhieuNghiepVus");
            migrationBuilder.DropColumn(name: "PhieuGocId", table: "PhieuNghiepVus");

            migrationBuilder.AddColumn<long>(
                name: "LoId",
                table: "PhieuNghiepVus",
                type: "bigint",
                computedColumnSql: "COALESCE([LoGocId], [dbo].[LoCuaPhieuGoc]([PhieuId]))",
                stored: false);

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_LoGocId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVus",
                columns: new[] { "LoGocId", "TrangThai", "LoaiPhieu" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNghiepVu_LoGoc",
                table: "PhieuNghiepVus",
                sql: "([LoaiPhieu] = N'DIEU_CHINH' AND [LoGocId] IS NULL) OR ([LoaiPhieu] <> N'DIEU_CHINH' AND [LoGocId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuDieuChinhs_PhieuGocId",
                table: "PhieuDieuChinhs",
                column: "PhieuGocId");

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVus_LoNuois_LoGocId",
                table: "PhieuNghiepVus",
                column: "LoGocId",
                principalTable: "LoNuois",
                principalColumn: "LoId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                EXEC(N'
                    CREATE TRIGGER dbo.TR_PhieuDieuChinhs_BaoVeLienKet
                    ON dbo.PhieuDieuChinhs AFTER INSERT, UPDATE, DELETE
                    AS
                    BEGIN
                        SET NOCOUNT ON;
                        IF EXISTS (
                            SELECT 1 FROM deleted AS d
                            JOIN dbo.PhieuNghiepVus AS p ON p.PhieuId = d.PhieuId)
                            THROW 51010, N''Liên kết phiếu gốc đã ghi không được sửa hoặc xóa.'', 1;

                        IF EXISTS (
                            SELECT 1 FROM inserted AS i
                            JOIN dbo.PhieuNghiepVus AS p ON p.PhieuId = i.PhieuId
                            WHERE p.LoGocId IS NOT NULL OR dbo.LoCuaPhieuGoc(i.PhieuGocId) IS NULL)
                            THROW 51011, N''Liên kết điều chỉnh phải trỏ tới chuỗi phiếu có lô hợp lệ.'', 1;
                    END;
                ');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNghiepVus_LoNuois_LoGocId",
                table: "PhieuNghiepVus");

            migrationBuilder.DropIndex(
                name: "IX_PhieuNghiepVus_LoGocId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVus");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNghiepVu_LoGoc",
                table: "PhieuNghiepVus");

            migrationBuilder.AddColumn<long>(name: "LoIdCu", table: "PhieuNghiepVus", nullable: true);
            migrationBuilder.AddColumn<long>(name: "PhieuGocId", table: "PhieuNghiepVus", nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                    UPDATE p SET LoIdCu = p.LoId, PhieuGocId = d.PhieuGocId
                    FROM dbo.PhieuNghiepVus AS p
                    LEFT JOIN dbo.PhieuDieuChinhs AS d ON d.PhieuId = p.PhieuId;
                ');
                """);

            migrationBuilder.DropColumn(name: "LoId", table: "PhieuNghiepVus");
            migrationBuilder.Sql("DROP FUNCTION dbo.LoCuaPhieuGoc;");
            migrationBuilder.DropTable(name: "PhieuDieuChinhs");
            migrationBuilder.DropColumn(name: "LoGocId", table: "PhieuNghiepVus");
            migrationBuilder.RenameColumn(name: "LoIdCu", table: "PhieuNghiepVus", newName: "LoId");
            migrationBuilder.AlterColumn<long>(name: "LoId", table: "PhieuNghiepVus",
                type: "bigint", nullable: false, oldClrType: typeof(long), oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVus_LoNuois_LoId", table: "PhieuNghiepVus", column: "LoId",
                principalTable: "LoNuois", principalColumn: "LoId", onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_PhieuNghiepVus_PhieuId_LoId",
                table: "PhieuNghiepVus",
                columns: new[] { "PhieuId", "LoId" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_LoId_TrangThai_LoaiPhieu",
                table: "PhieuNghiepVus",
                columns: new[] { "LoId", "TrangThai", "LoaiPhieu" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus",
                columns: new[] { "PhieuGocId", "LoId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNghiepVu_PhieuGoc",
                table: "PhieuNghiepVus",
                sql: "([LoaiPhieu] = N'DIEU_CHINH' AND [PhieuGocId] IS NOT NULL AND [PhieuGocId] <> [PhieuId]) OR ([LoaiPhieu] <> N'DIEU_CHINH' AND [PhieuGocId] IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNghiepVus_PhieuNghiepVus_PhieuGocId_LoId",
                table: "PhieuNghiepVus",
                columns: new[] { "PhieuGocId", "LoId" },
                principalTable: "PhieuNghiepVus",
                principalColumns: new[] { "PhieuId", "LoId" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
