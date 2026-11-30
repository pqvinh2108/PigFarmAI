using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeFeedQuota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "NguoiPhanChiaTen",
                table: "KeHoachCams",
                newName: "TenKhiPhanChia");

            migrationBuilder.RenameColumn(
                name: "NguoiCapNhatTen",
                table: "KeHoachCams",
                newName: "TenKhiCapNhat");

            migrationBuilder.AlterColumn<string>(
                name: "NguoiCapNhatId",
                table: "KeHoachCams",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldMaxLength: 450);

            migrationBuilder.CreateTable(
                name: "KeHoachCamTuans",
                columns: table => new
                {
                    KeHoachId = table.Column<long>(type: "bigint", nullable: false),
                    TuanSo = table.Column<int>(type: "int", nullable: false),
                    SoKg = table.Column<decimal>(type: "decimal(12,1)", precision: 12, scale: 1, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KeHoachCamTuans", x => new { x.KeHoachId, x.TuanSo });
                    table.CheckConstraint("CK_KeHoachCamTuan_SoKg", "[SoKg] >= 0");
                    table.CheckConstraint("CK_KeHoachCamTuan_TuanSo", "[TuanSo] BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "FK_KeHoachCamTuans_KeHoachCams_KeHoachId",
                        column: x => x.KeHoachId,
                        principalTable: "KeHoachCams",
                        principalColumn: "KeHoachId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                EXEC(N'
                    UPDATE dbo.KeHoachCams WITH (TABLOCKX, HOLDLOCK)
                    SET NguoiCapNhatId = NULLIF(NguoiCapNhatId, N''''),
                        NguoiPhanChiaId = NULLIF(NguoiPhanChiaId, N'''');

                    INSERT dbo.KeHoachCamTuans (KeHoachId, TuanSo, SoKg)
                    SELECT k.KeHoachId, w.TuanSo, w.SoKg
                    FROM dbo.KeHoachCams AS k
                    CROSS APPLY (VALUES (1, k.Week1Kg), (2, k.Week2Kg),
                        (3, k.Week3Kg), (4, k.Week4Kg)) AS w(TuanSo, SoKg)
                    WHERE w.SoKg IS NOT NULL;
                ');
                """);

            migrationBuilder.DropColumn(
                name: "Week1Kg",
                table: "KeHoachCams");

            migrationBuilder.DropColumn(
                name: "Week2Kg",
                table: "KeHoachCams");

            migrationBuilder.DropColumn(
                name: "Week3Kg",
                table: "KeHoachCams");

            migrationBuilder.DropColumn(
                name: "Week4Kg",
                table: "KeHoachCams");

            migrationBuilder.CreateIndex(
                name: "IX_KeHoachCams_NguoiCapNhatId",
                table: "KeHoachCams",
                column: "NguoiCapNhatId");

            migrationBuilder.CreateIndex(
                name: "IX_KeHoachCams_NguoiPhanChiaId",
                table: "KeHoachCams",
                column: "NguoiPhanChiaId");

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiCapNhatId",
                table: "KeHoachCams",
                column: "NguoiCapNhatId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiPhanChiaId",
                table: "KeHoachCams",
                column: "NguoiPhanChiaId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiCapNhatId",
                table: "KeHoachCams");

            migrationBuilder.DropForeignKey(
                name: "FK_KeHoachCams_AspNetUsers_NguoiPhanChiaId",
                table: "KeHoachCams");

            migrationBuilder.DropIndex(
                name: "IX_KeHoachCams_NguoiCapNhatId",
                table: "KeHoachCams");

            migrationBuilder.DropIndex(
                name: "IX_KeHoachCams_NguoiPhanChiaId",
                table: "KeHoachCams");

            migrationBuilder.RenameColumn(
                name: "TenKhiPhanChia",
                table: "KeHoachCams",
                newName: "NguoiPhanChiaTen");

            migrationBuilder.RenameColumn(
                name: "TenKhiCapNhat",
                table: "KeHoachCams",
                newName: "NguoiCapNhatTen");

            migrationBuilder.AlterColumn<string>(
                name: "NguoiCapNhatId",
                table: "KeHoachCams",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldMaxLength: 450,
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Week1Kg",
                table: "KeHoachCams",
                type: "decimal(12,1)",
                precision: 12,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Week2Kg",
                table: "KeHoachCams",
                type: "decimal(12,1)",
                precision: 12,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Week3Kg",
                table: "KeHoachCams",
                type: "decimal(12,1)",
                precision: 12,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Week4Kg",
                table: "KeHoachCams",
                type: "decimal(12,1)",
                precision: 12,
                scale: 1,
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                    UPDATE k SET Week1Kg = w.Week1Kg, Week2Kg = w.Week2Kg,
                        Week3Kg = w.Week3Kg, Week4Kg = w.Week4Kg
                    FROM dbo.KeHoachCams AS k
                    INNER JOIN (
                        SELECT KeHoachId,
                            MAX(CASE WHEN TuanSo = 1 THEN SoKg END) AS Week1Kg,
                            MAX(CASE WHEN TuanSo = 2 THEN SoKg END) AS Week2Kg,
                            MAX(CASE WHEN TuanSo = 3 THEN SoKg END) AS Week3Kg,
                            MAX(CASE WHEN TuanSo = 4 THEN SoKg END) AS Week4Kg
                        FROM dbo.KeHoachCamTuans GROUP BY KeHoachId
                    ) AS w ON w.KeHoachId = k.KeHoachId;
                ');
                """);

            migrationBuilder.DropTable(
                name: "KeHoachCamTuans");
        }
    }
}
