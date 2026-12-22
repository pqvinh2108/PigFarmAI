using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) 
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Chuong> Chuongs => Set<Chuong>();
    public DbSet<LoNuoi> LoNuois => Set<LoNuoi>();
    public DbSet<PhanCong> PhanCongs => Set<PhanCong>();
    public DbSet<PhieuNghiepVu> PhieuNghiepVus => Set<PhieuNghiepVu>();
    public DbSet<TepDinhKem> TepDinhKems => Set<TepDinhKem>();
    public DbSet<ChiTietGhiNhan> ChiTietGhiNhans => Set<ChiTietGhiNhan>();
    public DbSet<SoPhatSinh> SoPhatSinhs => Set<SoPhatSinh>();
    public DbSet<NhatKyNgay> NhatKyNgays => Set<NhatKyNgay>();
    public DbSet<LichSuXuLy> LichSuXuLys => Set<LichSuXuLy>();
    public DbSet<LoginAuditEvent> LoginAuditEvents => Set<LoginAuditEvent>();
    public DbSet<AiUsageEvent> AiUsageEvents => Set<AiUsageEvent>();
    public DbSet<LichSuHoiDapAI> LichSuHoiDapAIs => Set<LichSuHoiDapAI>();
    public DbSet<NguonHoiDapAI> NguonHoiDapAIs => Set<NguonHoiDapAI>();
    public DbSet<CauHinhHeThong> CauHinhHeThongs => Set<CauHinhHeThong>();

    public DbSet<KyKhoa> KyKhoas => Set<KyKhoa>();
    public DbSet<KeHoachCam> KeHoachCams => Set<KeHoachCam>();
    public DbSet<DeXuatCamTuan> DeXuatCamTuans => Set<DeXuatCamTuan>();
    public DbSet<HoSoTaiChinhLo> HoSoTaiChinhLos => Set<HoSoTaiChinhLo>();
    public DbSet<KhoanChiPhiLo> KhoanChiPhiLos => Set<KhoanChiPhiLo>();

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<PhieuNghiepVu>().Where(e => e.State == EntityState.Added))
        {
            var ticket = entry.Entity;
            if (ticket.LoaiPhieu != LoaiPhieuConstants.DieuChinh)
            {
                ticket.LoGocId = ticket.LoId;
                continue;
            }

            if (ticket.PhieuGocId is not { } sourceId)
                throw new InvalidOperationException("Phiếu điều chỉnh cần có phiếu gốc.");
            var sourceLot = await PhieuNghiepVus.AsNoTracking()
                .Where(p => p.PhieuId == sourceId).Select(p => (long?)p.LoId).SingleOrDefaultAsync(cancellationToken);
            if (sourceLot is null or <= 0 || sourceLot.Value != ticket.LoId)
                throw new InvalidOperationException("Phiếu điều chỉnh và phiếu gốc phải thuộc cùng lô.");
        }
        var touches = await PeriodWriteGuard.CollectAsync(this, cancellationToken);
        if (touches.Count == 0) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        var ownTransaction = Database.CurrentTransaction == null
            ? await Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            await PeriodWriteGuard.AssertOpenAsync(this, touches, cancellationToken);
            var count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (ownTransaction != null) await ownTransaction.CommitAsync(cancellationToken);
            return count;
        }
        finally
        {
            if (ownTransaction != null) await ownTransaction.DisposeAsync();
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Keep SQL names independent of plural DbSet names and provider DTOs.
        builder.Entity<CauHinhHeThong>().ToTable("CauHinhHeThong");
        builder.Entity<ChiTietGhiNhan>().ToTable("ChiTietGhiNhan");
        builder.Entity<Chuong>().ToTable("Chuong");
        builder.Entity<DeXuatCamTuan>().ToTable("DeXuatCamTuan");
        builder.Entity<HoSoTaiChinhLo>().ToTable("HoSoTaiChinhLo");
        builder.Entity<KeHoachCam>().ToTable("KeHoachCam");
        builder.Entity<KhoanChiPhiLo>().ToTable("KhoanChiPhiLo");
        builder.Entity<KyKhoa>().ToTable("KyKhoa");
        builder.Entity<LichSuHoiDapAI>().ToTable("LichSuHoiDapAI");
        builder.Entity<LichSuXuLy>().ToTable("LichSuXuLy");
        builder.Entity<LoNuoi>().ToTable("LoNuoi");
        builder.Entity<NguonHoiDapAI>().ToTable("NguonHoiDapAI");
        builder.Entity<NhatKyNgay>().ToTable("NhatKyNgay");
        builder.Entity<PhanCong>().ToTable("PhanCong");
        builder.Entity<PhieuNghiepVu>().ToTable("PhieuNghiepVu");
        builder.Entity<SoPhatSinh>().ToTable("SoPhatSinh");
        builder.Entity<TepDinhKem>().ToTable("TepDinhKem");

        builder.Entity<TepDinhKem>().Property(x => x.ContentType).HasColumnName("LoaiNoiDung");
        builder.Entity<PhieuNghiepVu>().Property(x => x.RequestKey).HasColumnName("KhoaYeuCau");
        builder.Entity<PhieuNghiepVu>().Property(x => x.RowVersion).HasColumnName("PhienBanDong");
        builder.Entity<DeXuatCamTuan>().Property(x => x.RowVersion).HasColumnName("PhienBanDong");
        builder.Entity<KeHoachCam>().Property(x => x.QuotaKg).HasColumnName("DinhMucKg");
        builder.Entity<KeHoachCam>().Property(x => x.WeekBaselineStock).HasColumnName("SoConKhiChiaTuan");
        builder.Entity<KeHoachCam>().Property(x => x.RowVersion).HasColumnName("PhienBanDong");
        builder.Entity<LoginAuditEvent>().Property(x => x.UserId).HasColumnName("NguoiDungId");
        builder.Entity<LoginAuditEvent>().Property(x => x.OccurredUtc).HasColumnName("ThoiDiemUtc");
        builder.Entity<LoginAuditEvent>().Property(x => x.Result).HasColumnName("KetQua");
        builder.Entity<LoginAuditEvent>().Property(x => x.Device).HasColumnName("ThietBi");
        builder.Entity<LoginAuditEvent>().Property(x => x.Browser).HasColumnName("TrinhDuyet");
        builder.Entity<LoginAuditEvent>().Property(x => x.OperatingSystem).HasColumnName("HeDieuHanh");
        builder.Entity<AiUsageEvent>().Property(x => x.UserId).HasColumnName("NguoiDungId");
        builder.Entity<AiUsageEvent>().Property(x => x.OccurredUtc).HasColumnName("ThoiDiemUtc");
        builder.Entity<AiUsageEvent>().Property(x => x.StatusCode).HasColumnName("MaTrangThai");
        builder.Entity<AiUsageEvent>().Property(x => x.Model).HasColumnName("MoHinh");
        builder.Entity<AiUsageEvent>().Property(x => x.InputTokens).HasColumnName("SoTokenDauVao");
        builder.Entity<AiUsageEvent>().Property(x => x.OutputTokens).HasColumnName("SoTokenDauRa");
        builder.Entity<AiUsageEvent>().Property(x => x.TotalTokens).HasColumnName("TongSoToken");

        builder.Entity<CauHinhHeThong>(entity =>
        {
            entity.Property(s => s.Id).ValueGeneratedNever();
            entity.Property(s => s.PhienBan).IsConcurrencyToken();
            entity.ToTable(t => t.HasCheckConstraint("CK_CauHinhHeThong_Id", "[Id] = 1"));
        });

        builder.Entity<LichSuHoiDapAI>(entity =>
        {
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(h => h.NguoiDungId);
            entity.HasIndex(h => new { h.NguoiDungId, h.PhamVi, h.LoId, h.KhoaQuyen, h.Id });
            entity.HasMany(h => h.CacNguon).WithOne().HasForeignKey(s => s.LichSuId);
        });

        builder.Entity<NguonHoiDapAI>(entity =>
        {
            entity.HasKey(s => new { s.LichSuId, s.ThuTu });
            entity.HasIndex(s => new { s.LoId, s.Ngay });
            entity.Property(s => s.LoaiNguon).HasDefaultValue(LoaiNguonAIConstants.Phieu);
        });

        builder.Entity<TepDinhKem>(entity =>
        {
            entity.HasKey(t => t.TepId);
            entity.HasOne(t => t.Phieu).WithMany().HasForeignKey(t => t.PhieuId);
        });

        // Chuong
        builder.Entity<Chuong>(entity =>
        {
            entity.HasKey(c => c.ChuongId);
            entity.HasIndex(c => c.MaChuong).IsUnique();
            entity.Property(c => c.MaChuong).HasMaxLength(50).IsRequired();
            entity.Property(c => c.TenChuong).HasMaxLength(150).IsRequired();
            
            // Check constraint SucChua > 0
            entity.ToTable(t => t.HasCheckConstraint("CK_Chuong_SucChua", "[SucChua] > 0"));
        });

        // LoNuoi
        builder.Entity<LoNuoi>(entity =>
        {
            entity.HasKey(l => l.LoId);
            entity.HasIndex(l => l.MaLo).IsUnique();
            entity.Property(l => l.MaLo).HasMaxLength(50).IsRequired();
            entity.Property(l => l.GhiChu).HasMaxLength(1000);

            entity.HasMany(l => l.Chuongs)
                .WithMany(c => c.LoNuois)
                .UsingEntity<Dictionary<string, object>>(
                    "LoNuoiChuongs",
                    link => link.HasOne<Chuong>().WithMany().HasForeignKey("ChuongId").OnDelete(DeleteBehavior.Restrict),
                    link => link.HasOne<LoNuoi>().WithMany().HasForeignKey("LoId"),
                    link =>
                    {
                        link.ToTable("LoNuoiChuong");
                        link.HasKey("LoId", "ChuongId");
                        link.IndexerProperty<int?>("SoCon");
                        link.IndexerProperty<long?>("ButToanTonId");
                    });
        });

        // PhanCong
        builder.Entity<PhanCong>(entity =>
        {
            entity.HasKey(p => p.PhanCongId);
            entity.HasIndex(p => new { p.NguoiDungId, p.LoId, p.TuLuc, p.DenLuc });

            // Check constraint DenLuc is null OR DenLuc > TuLuc
            entity.ToTable(t => t.HasCheckConstraint("CK_PhanCong_ThoiGian", "[DenLuc] IS NULL OR [DenLuc] > [TuLuc]"));

            // Quan he LoNuoi -> PhanCong: Khong xoa day chuyen
            entity.HasOne(p => p.LoNuoi)
                .WithMany(l => l.PhanCongs)
                .HasForeignKey(p => p.LoId)
                .OnDelete(DeleteBehavior.Restrict);

            // Quan he ApplicationUser -> PhanCong: Khong xoa day chuyen
            entity.HasOne(p => p.NguoiDung)
                .WithMany()
                .HasForeignKey(p => p.NguoiDungId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // PhieuNghiepVu
        builder.Entity<PhieuNghiepVu>(entity =>
        {
            entity.HasKey(p => p.PhieuId);
            entity.HasIndex(p => new { p.LoGocId, p.TrangThai, p.LoaiPhieu });
            entity.HasIndex(p => p.MaPhieu).IsUnique();
            entity.HasIndex(p => p.RequestKey).IsUnique();
            entity.Property(p => p.MaPhieu).HasMaxLength(50).IsRequired();
            entity.Property(p => p.LoaiPhieu).HasMaxLength(30).IsRequired();
            entity.Property(p => p.TrangThai).HasMaxLength(30).IsRequired();

            entity.Ignore(p => p.PhieuGocId);
            entity.ToTable(table => table.HasCheckConstraint("CK_PhieuNghiepVu_LoGoc",
                $"([LoaiPhieu] = N'{LoaiPhieuConstants.DieuChinh}' AND [LoGocId] IS NULL) " +
                $"OR ([LoaiPhieu] <> N'{LoaiPhieuConstants.DieuChinh}' AND [LoGocId] IS NOT NULL)"));
            entity.HasOne<LoNuoi>().WithMany().HasForeignKey(p => p.LoGocId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(p => p.LienKetDieuChinh).WithOne()
                .HasForeignKey<PhieuDieuChinh>(p => p.PhieuId);
            entity.Navigation(p => p.LienKetDieuChinh).AutoInclude();

            // LoId is calculated on read. LoGocId is the stored foreign key.
            var effectiveLot = entity.Property(p => p.LoId)
                .HasComputedColumnSql("COALESCE([LoGocId], [dbo].[LoCuaPhieuGoc]([PhieuId]))", stored: false)
                .ValueGeneratedNever().Metadata;
            effectiveLot.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            effectiveLot.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
            entity.Property(p => p.LoGocId).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);

            entity.HasOne(p => p.LoNuoi)
                .WithMany(l => l.PhieuNghiepVus)
                .HasForeignKey(p => p.LoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.NguoiLap)
                .WithMany()
                .HasForeignKey(p => p.NguoiLapId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.NguoiXacNhan)
                .WithMany()
                .HasForeignKey(p => p.NguoiXacNhanId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<PhieuDieuChinh>(entity =>
        {
            entity.HasKey(p => p.PhieuId);
            entity.ToTable("PhieuDieuChinh", table =>
            {
                table.HasCheckConstraint("CK_PhieuDieuChinh_ThuTu", "[PhieuGocId] < [PhieuId]");
                table.UseSqlOutputClause(false);
            });
            entity.HasOne<PhieuNghiepVu>().WithMany().HasForeignKey(p => p.PhieuGocId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ChiTietGhiNhan
        builder.Entity<ChiTietGhiNhan>(entity =>
        {
            entity.HasKey(c => c.ChiTietId);
            entity.HasIndex(c => new { c.LoaiGhiNhan, c.PhatSinhLuc, c.PhieuId });
            entity.HasIndex(c => new { c.PhieuId, c.STT }).IsUnique();
            entity.Property(c => c.LoaiGhiNhan).HasMaxLength(30).IsRequired();
            entity.Property(c => c.SoKg).HasPrecision(12, 3);

            entity.HasOne(c => c.PhieuNghiepVu)
                .WithMany(p => p.ChiTietGhiNhans)
                .HasForeignKey(c => c.PhieuId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // SoPhatSinh
        builder.Entity<SoPhatSinh>(entity =>
        {
            entity.HasKey(s => s.ButToanId);

            entity.UseTptMappingStrategy();

            entity.HasOne(s => s.PhieuCanCu)
                .WithMany(p => p.SoPhatSinhs)
                .HasForeignKey(s => s.PhieuCanCuId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ButToanGoc>(entity =>
        {
            entity.ToTable("ButToanGoc");
            entity.HasOne(s => s.ChiTiet).WithOne(c => c.SoPhatSinh)
                .HasForeignKey<ButToanGoc>(s => s.ChiTietId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ButToanDao>(entity =>
        {
            entity.ToTable("ButToanDao");
            entity.HasOne(s => s.ButToanGoc).WithOne()
                .HasForeignKey<ButToanDao>(s => s.ButToanGocId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<KyKhoa>(entity =>
        {
            entity.HasKey(k => k.KyId);
            entity.Property(k => k.Thang).HasColumnType("date");
            entity.HasIndex(k => new { k.LoId, k.Thang }).IsUnique();
            entity.HasOne(k => k.LoNuoi).WithMany().HasForeignKey(k => k.LoId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(k => k.NguoiKhoa).WithMany().HasForeignKey(k => k.NguoiKhoaId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("CK_KyKhoa_DauThang", "DAY([Thang]) = 1"));
        });

        builder.Entity<KeHoachCam>(entity =>
        {
            entity.HasKey(k => k.KeHoachId);
            entity.Property(k => k.Thang).HasColumnType("date");
            entity.HasIndex(k => new { k.LoId, k.Thang }).IsUnique();
            entity.Property(k => k.QuotaKg).HasPrecision(12, 1);
            entity.HasMany(k => k.CacTuan).WithOne(t => t.KeHoach).HasForeignKey(t => t.KeHoachId);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(k => k.NguoiCapNhatId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(k => k.NguoiPhanChiaId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(k => k.RowVersion).IsRowVersion();

            entity.HasOne(k => k.LoNuoi)
                .WithMany()
                .HasForeignKey(k => k.LoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_KeHoachCam_DauThang", "DAY([Thang]) = 1");
                t.HasCheckConstraint("CK_KeHoachCam_DinhMucDuong", "[DinhMucKg] >= 0");
            });
        });
        builder.Entity<KeHoachCamTuan>(entity =>
        {
            entity.ToTable("KeHoachCamTuan", t =>
            {
                t.HasCheckConstraint("CK_KeHoachCamTuan_TuanSo", "[TuanSo] BETWEEN 1 AND 4");
                t.HasCheckConstraint("CK_KeHoachCamTuan_SoKg", "[SoKg] >= 0");
            });
            entity.HasKey(t => new { t.KeHoachId, t.TuanSo });
            entity.Property(t => t.SoKg).HasPrecision(12, 1);
        });
        // NhatKyNgay
        builder.Entity<NhatKyNgay>(entity =>
        {
            entity.HasKey(n => n.NhatKyId);
            entity.HasIndex(n => new { n.LoId, n.Ngay }).IsUnique();
            entity.Property(n => n.Ngay).HasColumnType("date");

            entity.HasOne(n => n.LoNuoi)
                .WithMany(l => l.NhatKyNgays)
                .HasForeignKey(n => n.LoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(n => n.NguoiChot)
                .WithMany()
                .HasForeignKey(n => n.NguoiChotId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // LichSuXuLy
        builder.Entity<LichSuXuLy>(entity =>
        {
            entity.HasKey(l => l.LichSuId);
            entity.HasIndex(l => new { l.PhieuId, l.ThoiDiem });
            entity.Property(l => l.HanhDong).HasMaxLength(50).IsRequired();
            entity.Property(l => l.NoiDung).HasMaxLength(1000);

            entity.HasOne(l => l.NguoiDung)
                .WithMany()
                .HasForeignKey(l => l.NguoiDungId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.Phieu)
                .WithMany(p => p.LichSuXuLys)
                .HasForeignKey(l => l.PhieuId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<HoSoTaiChinhLo>(entity =>
        {
            entity.HasKey(h => h.HoSoId);
            entity.HasIndex(h => h.LoId).IsUnique();
            entity.Property(h => h.TienGiong).HasPrecision(18, 0);
            entity.Property(h => h.DonGiaBanKg).HasPrecision(18, 0);
            entity.Property(h => h.SoKgBanTuyChon).HasPrecision(12, 2);
            entity.Property(h => h.TienBanHeo).HasPrecision(18, 0);
            entity.Property(h => h.GhiChu).HasMaxLength(1000);
            entity.Property(h => h.NguoiCapNhatId).HasMaxLength(450).IsRequired();

            entity.HasOne(h => h.LoNuoi)
                .WithMany()
                .HasForeignKey(h => h.LoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(h => h.NguoiCapNhat)
                .WithMany()
                .HasForeignKey(h => h.NguoiCapNhatId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<KhoanChiPhiLo>(entity =>
        {
            entity.HasKey(k => k.ChiPhiId);
            entity.HasIndex(k => new { k.LoId, k.LoaiChiPhi, k.NgayPhatSinh });
            entity.Property(k => k.LoaiChiPhi).HasMaxLength(30).IsRequired();
            entity.Property(k => k.NgayPhatSinh).HasColumnType("date");
            entity.Property(k => k.NoiDung).HasMaxLength(300).IsRequired();
            entity.Property(k => k.SoLuongBao).HasPrecision(10, 2);
            entity.Property(k => k.KgMoiBao).HasPrecision(8, 2);
            entity.Property(k => k.DonGia).HasPrecision(18, 0);
            entity.Property(k => k.SoTienNhap).HasPrecision(18, 0);
            // Match decimal.Round (ties to even) for positive amounts. SQL ROUND alone rounds ties up.
            entity.Property(k => k.ThanhTien).HasPrecision(18, 0).HasComputedColumnSql(
                "CONVERT(decimal(18,0), CASE WHEN [LoaiChiPhi] = N'CAM' THEN ROUND([SoLuongBao] * [DonGia], 0) - CASE WHEN ([SoLuongBao] * [DonGia]) % 2 = 0.50 THEN 1 ELSE 0 END ELSE [SoTienNhap] END)", stored: false);
            entity.ToTable(t => t.HasCheckConstraint("CK_KhoanChiPhiLos_SoTien",
                "([LoaiChiPhi] = N'CAM' AND [SoLuongBao] IS NOT NULL AND [SoLuongBao] > 0 AND [DonGia] IS NOT NULL AND [DonGia] > 0 AND [SoTienNhap] IS NULL) OR ([LoaiChiPhi] <> N'CAM' AND [SoLuongBao] IS NULL AND [KgMoiBao] IS NULL AND [DonGia] IS NULL AND [SoTienNhap] IS NOT NULL AND [SoTienNhap] > 0)"));
            entity.Property(k => k.GhiChu).HasMaxLength(500);
            entity.Property(k => k.NguoiTaoId).HasMaxLength(450).IsRequired();

            entity.HasOne(k => k.LoNuoi)
                .WithMany()
                .HasForeignKey(k => k.LoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(k => k.NguoiTao)
                .WithMany()
                .HasForeignKey(k => k.NguoiTaoId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
