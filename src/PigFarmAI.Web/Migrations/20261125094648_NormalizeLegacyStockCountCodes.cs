using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PigFarmAI.Web.Migrations;

public partial class NormalizeLegacyStockCountCodes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "MaPhieuCu",
            table: "PhieuNghiepVus",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.Sql("""
            EXEC(N'
                DECLARE @PhieuId bigint, @Candidate datetime2, @NewCode nvarchar(50);
                DECLARE legacy_codes CURSOR LOCAL STATIC READ_ONLY FOR
                    SELECT PhieuId, TaoLuc
                    FROM dbo.PhieuNghiepVus
                    WHERE LoaiPhieu = N''KIEM_DEM''
                      AND LEN(MaPhieu) = 35
                      AND LEFT(MaPhieu, 3) = N''KD-''
                      AND SUBSTRING(MaPhieu, 4, 32) COLLATE Latin1_General_100_BIN2 NOT LIKE N''%[^0-9a-fA-F]%''
                    ORDER BY TaoLuc, PhieuId;

                OPEN legacy_codes;
                FETCH NEXT FROM legacy_codes INTO @PhieuId, @Candidate;
                WHILE @@FETCH_STATUS = 0
                BEGIN
                    SET @NewCode = N''KD-'' + CONVERT(char(8), @Candidate, 112)
                        + REPLACE(CONVERT(char(8), @Candidate, 108), '':'', '''');

                    WHILE EXISTS (SELECT 1 FROM dbo.PhieuNghiepVus WHERE MaPhieu = @NewCode)
                    BEGIN
                        SET @Candidate = DATEADD(second, 1, @Candidate);
                        SET @NewCode = N''KD-'' + CONVERT(char(8), @Candidate, 112)
                            + REPLACE(CONVERT(char(8), @Candidate, 108), '':'', '''');
                    END;

                    UPDATE dbo.PhieuNghiepVus
                    SET MaPhieuCu = MaPhieu, MaPhieu = @NewCode
                    WHERE PhieuId = @PhieuId;

                    FETCH NEXT FROM legacy_codes INTO @PhieuId, @Candidate;
                END;
                CLOSE legacy_codes;
                DEALLOCATE legacy_codes;
            ');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            EXEC(N'UPDATE dbo.PhieuNghiepVus
                SET MaPhieu = MaPhieuCu
                WHERE MaPhieuCu IS NOT NULL;');
            """);

        migrationBuilder.DropColumn(name: "MaPhieuCu", table: "PhieuNghiepVus");
    }
}
