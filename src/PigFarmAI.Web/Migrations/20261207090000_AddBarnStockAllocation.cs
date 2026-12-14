using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PigFarmAI.Web.Data;

namespace PigFarmAI.Web.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261207090000_AddBarnStockAllocation")]
public sealed class AddBarnStockAllocation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("SoCon", "LoNuoiChuongs", type: "int", nullable: true);
        migrationBuilder.AddColumn<long>("ButToanTonId", "LoNuoiChuongs", type: "bigint", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("SoCon", "LoNuoiChuongs");
        migrationBuilder.DropColumn("ButToanTonId", "LoNuoiChuongs");
    }
}
