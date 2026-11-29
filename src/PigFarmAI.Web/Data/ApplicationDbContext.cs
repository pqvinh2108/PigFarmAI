using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models;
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
    public DbSet<CauHinhHeThong> CauHinhHeThongs => Set<CauHinhHeThong>();

    public DbSet<KyKhoa> KyKhoas => Set<KyKhoa>();
    public DbSet<KeHoachCam> KeHoachCams => Set<KeHoachCam>();

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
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
                    link => link.HasKey("LoId", "ChuongId"));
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
            entity.HasIndex(p => new { p.LoId, p.TrangThai, p.LoaiPhieu });
            entity.HasIndex(p => p.MaPhieu).IsUnique();
            entity.HasIndex(p => p.RequestKey).IsUnique();
            entity.Property(p => p.MaPhieu).HasMaxLength(50).IsRequired();
            entity.Property(p => p.LoaiPhieu).HasMaxLength(30).IsRequired();
            entity.Property(p => p.TrangThai).HasMaxLength(30).IsRequired();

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

            entity.ToTable(t => t.HasCheckConstraint("CK_SoPhatSinh_Nguon", 
                "([ChiTietNguonId] IS NOT NULL AND [DaoButToanId] IS NULL) OR ([ChiTietNguonId] IS NULL AND [DaoButToanId] IS NOT NULL)"));

            entity.HasOne(s => s.ChiTietNguon)
                .WithOne(c => c.SoPhatSinh)
                .HasForeignKey<SoPhatSinh>(s => s.ChiTietNguonId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.DaoButToan)
                .WithMany()
                .HasForeignKey(s => s.DaoButToanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.PhieuCanCu)
                .WithMany(p => p.SoPhatSinhs)
                .HasForeignKey(s => s.PhieuCanCuId)
                .OnDelete(DeleteBehavior.Restrict);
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
            entity.Property(k => k.Week1Kg).HasPrecision(12, 1);
            entity.Property(k => k.Week2Kg).HasPrecision(12, 1);
            entity.Property(k => k.Week3Kg).HasPrecision(12, 1);
            entity.Property(k => k.Week4Kg).HasPrecision(12, 1);
            entity.Property(k => k.RowVersion).IsRowVersion();

            entity.HasOne(k => k.LoNuoi)
                .WithMany()
                .HasForeignKey(k => k.LoId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_KeHoachCam_DauThang", "DAY([Thang]) = 1");
                t.HasCheckConstraint("CK_KeHoachCam_QuotaDuong", "[QuotaKg] >= 0");
            });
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
    }
}
