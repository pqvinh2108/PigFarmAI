using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations
{
    /// <inheritdoc />
    public partial class ExtendAiSourceMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "TrangThaiNhatKyKhiTraLoi",
                table: "NguonHoiDapAIs",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "MaLoKhiTraLoi",
                table: "NguonHoiDapAIs",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<long>(
                name: "LoId",
                table: "NguonHoiDapAIs",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<string>(
                name: "LoaiNguon",
                table: "NguonHoiDapAIs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "PHIEU");

            migrationBuilder.AddColumn<string>(
                name: "MaThamChieu",
                table: "NguonHoiDapAIs",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhamViKhiTraLoi",
                table: "NguonHoiDapAIs",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LoaiNguon",
                table: "NguonHoiDapAIs");

            migrationBuilder.DropColumn(
                name: "MaThamChieu",
                table: "NguonHoiDapAIs");

            migrationBuilder.DropColumn(
                name: "PhamViKhiTraLoi",
                table: "NguonHoiDapAIs");

            migrationBuilder.AlterColumn<string>(
                name: "TrangThaiNhatKyKhiTraLoi",
                table: "NguonHoiDapAIs",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "MaLoKhiTraLoi",
                table: "NguonHoiDapAIs",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<long>(
                name: "LoId",
                table: "NguonHoiDapAIs",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);
        }
    }
}
