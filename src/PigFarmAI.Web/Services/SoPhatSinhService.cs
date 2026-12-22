using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;

namespace PigFarmAI.Web.Services;

public interface ISoPhatSinhService
{
    Task<int> GetCurrentStockAsync(long loId);
    Task<Dictionary<long, int>> GetCurrentStocksAsync(IEnumerable<long> loIds);
    Task<Dictionary<long, BatchStockState>> GetCurrentStockStatesAsync(IEnumerable<long> loIds);
    Task<int> GetStockAtTimeAsync(long loId, DateTime atTime);
    Task<List<SoPhatSinhHistoryItemViewModel>> GetLedgerHistoryAsync(long loId);
    Task<(bool Success, string? ErrorMessage)> PostApprovedPhieuAsync(long phieuId, string userId);
    Task<(bool Success, string? ErrorMessage)> PostDieuChinhPhieuAsync(long dieuChinhPhieuId, string userId);
    Task<(bool IsValid, string? ErrorMessage)> ValidateStockTimelineAsync(long loId, DateTime atTime, int deltaSoCon);
    Task AddAuditLogAsync(string userId, long? phieuId, string hanhDong, string? noiDung, string? truocJson = null, string? sauJson = null);
}

public readonly record struct BatchStockState(int Count, long Revision);

public class SoPhatSinhService : ISoPhatSinhService
{
    private readonly ApplicationDbContext _context;

    public SoPhatSinhService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> GetCurrentStockAsync(long loId)
    {
        return await GetStockAtTimeAsync(loId, DateTime.MaxValue);
    }

    public async Task<Dictionary<long, int>> GetCurrentStocksAsync(IEnumerable<long> loIds)
    {
        var states = await GetCurrentStockStatesAsync(loIds);
        return states.ToDictionary(entry => entry.Key, entry => entry.Value.Count);
    }

    public async Task<Dictionary<long, BatchStockState>> GetCurrentStockStatesAsync(IEnumerable<long> loIds)
    {
        if (loIds == null) return [];
        var idList = loIds.Distinct().ToList();
        if (idList.Count == 0) return [];

        var entries = await _context.SoPhatSinhs
            .AsNoTracking()
            .Where(s => s.PhieuCanCu != null && idList.Contains(s.PhieuCanCu.LoId))
            .Select(s => new
            {
                LoId = s.PhieuCanCu!.LoId,
                s.ButToanId,
                NguonLoai = (s as ButToanGoc)!.ChiTiet!.LoaiGhiNhan,
                NguonSoCon = (s as ButToanGoc)!.ChiTiet!.SoCon ?? 0,
                DaoLoai = (s as ButToanDao)!.ButToanGoc!.ChiTiet!.LoaiGhiNhan,
                DaoSoCon = (s as ButToanDao)!.ButToanGoc!.ChiTiet!.SoCon ?? 0
            })
            .ToListAsync();

        var result = idList.ToDictionary(id => id, _ => default(BatchStockState));

        foreach (var s in entries)
        {
            var count = s.NguonLoai != null ? s.NguonSoCon : -s.DaoSoCon;
            var delta = (s.NguonLoai ?? s.DaoLoai) switch
            {
                LoaiGhiNhanConstants.MoDan => count,
                LoaiGhiNhanConstants.Chet or LoaiGhiNhanConstants.XuatDan => -count,
                _ => 0
            };
            if (delta == 0) continue;
            var current = result[s.LoId];
            result[s.LoId] = new(current.Count + delta, Math.Max(current.Revision, s.ButToanId));
        }

        return result;
    }

    public async Task<int> GetStockAtTimeAsync(long loId, DateTime atTime)
    {
        var entries = await _context.SoPhatSinhs
            .Include(s => (s as ButToanGoc)!.ChiTiet)
            .Include(s => (s as ButToanDao)!.ButToanGoc)
                .ThenInclude(d => d!.ChiTiet)
            .Where(s => s.PhieuCanCu!.LoId == loId &&
                ((DateTime?)(s as ButToanGoc)!.ChiTiet!.PhatSinhLuc ?? (s as ButToanDao)!.PhatSinhLuc ?? s.GhiSoLuc) <= atTime)
            .ToListAsync();

        int stock = 0;
        foreach (var s in entries)
        {
            if (s.ChiTietNguon != null)
            {
                int count = s.ChiTietNguon.SoCon ?? 0;
                switch (s.ChiTietNguon.LoaiGhiNhan)
                {
                    case LoaiGhiNhanConstants.MoDan:
                        stock += count;
                        break;
                    case LoaiGhiNhanConstants.Chet:
                    case LoaiGhiNhanConstants.XuatDan:
                        stock -= count;
                        break;
                }
            }
            else if (s.DaoButToan?.ChiTietNguon != null)
            {
                int count = s.DaoButToan.ChiTietNguon.SoCon ?? 0;
                switch (s.DaoButToan.ChiTietNguon.LoaiGhiNhan)
                {
                    case LoaiGhiNhanConstants.MoDan:
                        stock -= count;
                        break;
                    case LoaiGhiNhanConstants.Chet:
                    case LoaiGhiNhanConstants.XuatDan:
                        stock += count;
                        break;
                }
            }
        }

        return stock;
    }

    public async Task<(bool IsValid, string? ErrorMessage)> ValidateStockTimelineAsync(long loId, DateTime atTime, int deltaSoCon)
    {
        var history = await GetLedgerHistoryAsync(loId);
        var movements = history.Select(h => new StockMovement(h.PhatSinhLuc, h.BienDong))
            .Append(new StockMovement(atTime, deltaSoCon));
        return StockTimeline.IsNonNegative(movements)
            ? (true, null)
            : (false, "Biến động làm âm số đàn tại một thời điểm. Vui lòng kiểm tra thời điểm phát sinh và số lượng.");
    }
    public async Task<List<SoPhatSinhHistoryItemViewModel>> GetLedgerHistoryAsync(long loId)
    {
        var entries = await _context.SoPhatSinhs
            .Include(s => s.PhieuCanCu)
            .Include(s => (s as ButToanGoc)!.ChiTiet)
            .Include(s => (s as ButToanDao)!.ButToanGoc)
                .ThenInclude(d => d!.ChiTiet)
            .Where(s => s.PhieuCanCu!.LoId == loId)
            .OrderBy(s => (DateTime?)(s as ButToanGoc)!.ChiTiet!.PhatSinhLuc ?? (s as ButToanDao)!.PhatSinhLuc ?? s.GhiSoLuc)
            .ThenBy(s => s.ButToanId)
            .ToListAsync();

        var history = new List<SoPhatSinhHistoryItemViewModel>();
        int runningBalance = 0;

        foreach (var s in entries)
        {
            string loaiBienDong = "";
            string loaiGhiNhan = "";
            bool laButToanDao = false;
            int change = 0;
            string noiDung = "";
            DateTime phatSinhLuc = s.ChiTietNguon?.PhatSinhLuc ?? (s as ButToanDao)?.PhatSinhLuc ?? s.GhiSoLuc;

            if (s.ChiTietNguon != null)
            {
                int count = s.ChiTietNguon.SoCon ?? 0;
                noiDung = s.ChiTietNguon.NoiDung ?? "";
                loaiGhiNhan = s.ChiTietNguon.LoaiGhiNhan;
                switch (s.ChiTietNguon.LoaiGhiNhan)
                {
                    case LoaiGhiNhanConstants.MoDan:
                        loaiBienDong = "Mở đàn (+) ban đầu";
                        change = count;
                        break;
                    case LoaiGhiNhanConstants.Chet:
                        loaiBienDong = "Heo chết (-)";
                        change = -count;
                        break;
                    case LoaiGhiNhanConstants.XuatDan:
                        loaiBienDong = "Xuất bán (-)";
                        change = -count;
                        break;
                }
            }
            else if (s.DaoButToan?.ChiTietNguon != null)
            {
                int count = s.DaoButToan.ChiTietNguon.SoCon ?? 0;
                noiDung = $"Đảo bút toán #{s.DaoButToanId}";
                loaiGhiNhan = s.DaoButToan.ChiTietNguon.LoaiGhiNhan;
                laButToanDao = true;
                switch (s.DaoButToan.ChiTietNguon.LoaiGhiNhan)
                {
                    case LoaiGhiNhanConstants.MoDan:
                        loaiBienDong = "Đảo mở đàn (-)";
                        change = -count;
                        break;
                    case LoaiGhiNhanConstants.Chet:
                        loaiBienDong = "Đảo heo chết (+)";
                        change = count;
                        break;
                    case LoaiGhiNhanConstants.XuatDan:
                        loaiBienDong = "Đảo xuất bán (+)";
                        change = count;
                        break;
                }
            }

            runningBalance += change;

            history.Add(new SoPhatSinhHistoryItemViewModel
            {
                ButToanId = s.ButToanId,
                PhieuCanCuId = s.PhieuCanCuId,
                GhiSoLuc = s.GhiSoLuc,
                PhatSinhLuc = phatSinhLuc,
                MaPhieu = s.PhieuCanCu?.MaPhieu ?? "",
                LoaiBienDong = loaiBienDong,
                LoaiGhiNhan = loaiGhiNhan,
                LaButToanDao = laButToanDao,
                BienDong = change,
                SoDanSauBienDong = runningBalance,
                NoiDung = noiDung
            });
        }

        return history;
    }

    public async Task<(bool Success, string? ErrorMessage)> PostApprovedPhieuAsync(long phieuId, string userId)
    {
        if (_context.Database.CurrentTransaction == null)
            return (false, "Ghi sổ phải được thực hiện trong một giao dịch database.");

        var phieu = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == phieuId);

        if (phieu == null)
        {
            return (false, "Không tìm thấy phiếu nghiệp vụ.");
        }

        if (phieu.TrangThai != TrangThaiPhieuConstants.ChinhThuc)
        {
            return (false, "Phiếu chưa ở trạng thái Chính thức, không thể ghi vào sổ phát sinh.");
        }

        // Khóa hàng Lô nuôi ở mức SQL Server (Row Lock) chống tương tranh đồng thời
        await _context.Database.ExecuteSqlRawAsync(
            "SELECT LoId FROM LoNuoi WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieu.LoId);

        var postingDays = phieu.ChiTietGhiNhans.Select(d => d.PhatSinhLuc.Date).Distinct().ToList();
        if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == phieu.LoId && postingDays.Contains(n.Ngay) && n.ChotLuc != null))
            return (false, "Ngày nghiệp vụ đã chốt. Cần mở chốt trước khi xác nhận phiếu.");
        if (phieu.LoaiPhieu == LoaiPhieuConstants.KiemDem)
        {
            var countRows = phieu.ChiTietGhiNhans.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.KiemDem).ToList();
            if (countRows.Count != 1 || phieu.ChiTietGhiNhans.Count != 1 || countRows[0].SoKg.HasValue || countRows[0].SoCon is null or < 0 or > 100000)
                return (false, "Phiếu kiểm đếm cần một dòng số đếm hợp lệ.");
            var count = countRows[0];
            var openedAt = await TicketSemantics.OpeningAtAsync(_context, phieu.LoId);
            if (!openedAt.HasValue || count.PhatSinhLuc < openedAt.Value || count.PhatSinhLuc > DateTime.Now.AddMinutes(5))
                return (false, "Thời điểm kiểm đếm phải từ lúc mở đàn đến hiện tại.");
            count.SoSachTaiKiemDem = await GetStockAtTimeAsync(phieu.LoId, count.PhatSinhLuc);
            count.DoiChieuLuc = count.SoCon == count.SoSachTaiKiemDem ? DateTime.Now : null;
        }
        if (phieu.LoaiPhieu == LoaiPhieuConstants.CanMau)
        {
            var weighRows = phieu.ChiTietGhiNhans.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau).ToList();
            if (weighRows.Count == 0 || weighRows.Any(d => (d.SoCon ?? 0) <= 0 || (d.SoKg ?? 0) <= 0))
                return (false, "Phiếu cân mẫu cần ít nhất một dòng số con và khối lượng mẫu hợp lệ.");
            var openedAt = await TicketSemantics.OpeningAtAsync(_context, phieu.LoId);
            if (!openedAt.HasValue || weighRows.Any(d => d.PhatSinhLuc < openedAt.Value || d.PhatSinhLuc > DateTime.Now.AddMinutes(5)))
                return (false, "Thời điểm cân mẫu phải từ lúc mở đàn đến hiện tại.");
        }
        var eligibleDetails = phieu.ChiTietGhiNhans
            .Where(ct => ct.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan ||
                         ct.LoaiGhiNhan == LoaiGhiNhanConstants.Chet ||
                         ct.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan)
            .ToList();

        if (eligibleDetails.Count == 0)
        {
            // Phiếu chỉ có Cám hoặc Quan sát -> Không ảnh hưởng số đàn, ghi audit log và kết thúc
            await AddAuditLogAsync(userId, phieu.PhieuId, LichSuHanhDongConstants.GhiSo, 
                $"Phiếu {phieu.MaPhieu} không có dòng biến động số đàn (chỉ ghi nhận cám/quan sát).");
            await _context.SaveChangesAsync();
            return (true, null);
        }

        // Kiểm tra xem tất cả các dòng đã được ghi sổ chưa (Idempotency)
        var detailIds = eligibleDetails.Select(ct => ct.ChiTietId).ToList();
        var existingPostedIds = await _context.SoPhatSinhs.OfType<ButToanGoc>()
            .Where(s => detailIds.Contains(s.ChiTietId))
            .Select(s => s.ChiTietId)
            .ToListAsync();

        var unpostedDetails = eligibleDetails.Where(ct => !existingPostedIds.Contains(ct.ChiTietId)).ToList();
        if (unpostedDetails.Count == 0)
        {
            // Đã ghi sổ trước đó rồi -> Idempotent, không ghi trùng
            return (true, null);
        }

        if (phieu.LoaiPhieu == LoaiPhieuConstants.MoLo)
        {
            var placement = await _context.LoNuois
                .Where(l => l.LoId == phieu.LoId && l.DangHoatDong)
                .Select(l => new
                {
                    HasBarns = l.Chuongs.Any(),
                    HasInactiveBarn = l.Chuongs.Any(c => !c.DangHoatDong),
                    Capacity = l.Chuongs.Sum(c => (long)c.SucChua)
                })
                .SingleOrDefaultAsync();
            if (placement == null || placement.HasInactiveBarn)
                return (false, "Lô và các chuồng đã gắn phải đang hoạt động khi xác nhận mở đàn.");
            if (!placement.HasBarns && !TicketSemantics.IsExcelOpening(phieu))
                return (false, "Cần gắn chuồng đang hoạt động trước khi xác nhận phiếu mở đàn lập thủ công.");

            var openingCount = eligibleDetails.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
                .Sum(d => d.SoCon ?? 0);
            if (openingCount <= 0)
                return (false, "Số heo mở đàn phải lớn hơn 0.");
            if (placement.HasBarns && openingCount > placement.Capacity)
                return (false, $"Số heo mở đàn phải từ 1 đến {placement.Capacity} con theo sức chứa hiện tại của chuồng.");
            phieu.SucChuaTaiMo = placement.HasBarns ? (int)Math.Min(placement.Capacity, int.MaxValue) : null;
        }

        var history = await GetLedgerHistoryAsync(phieu.LoId);
        var movements = history.Select(h => new StockMovement(h.PhatSinhLuc, h.BienDong))
            .Concat(unpostedDetails.Select(ct => new StockMovement(ct.PhatSinhLuc,
                ct.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan ? ct.SoCon ?? 0 : -(ct.SoCon ?? 0))));
        if (!StockTimeline.IsNonNegative(movements))
            return (false, "Không thể ghi sổ vì tổng biến động làm âm đàn tại một thời điểm phát sinh.");
        // Ghi các bút toán vào sổ phát sinh
        foreach (var ct in unpostedDetails)
        {
            var butToan = new ButToanGoc
            {
                ChiTietId = ct.ChiTietId,
                PhieuCanCuId = phieu.PhieuId,
                GhiSoLuc = DateTime.Now
            };
            _context.SoPhatSinhs.Add(butToan);
        }

        // Ghi nhật ký kiểm toán LichSuXuLy
        await AddAuditLogAsync(userId, phieu.PhieuId, LichSuHanhDongConstants.GhiSo,
            $"Ghi {unpostedDetails.Count} bút toán vào Sổ phát sinh số đàn từ phiếu chính thức {phieu.MaPhieu}.");

        await _context.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Success, string? ErrorMessage)> PostDieuChinhPhieuAsync(long dieuChinhPhieuId, string userId)
    {
        if (_context.Database.CurrentTransaction == null)
            return (false, "Điều chỉnh phải được thực hiện trong một giao dịch database.");

        var phieuDieuChinh = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == dieuChinhPhieuId);

        if (phieuDieuChinh == null || phieuDieuChinh.PhieuGocId is not { } phieuGocId)
            return (false, "Không tìm thấy phiếu điều chỉnh hoặc liên kết phiếu gốc.");

        var phieuGoc = await _context.PhieuNghiepVus
            .Include(p => p.ChiTietGhiNhans)
            .FirstOrDefaultAsync(p => p.PhieuId == phieuGocId);

        if (phieuGoc == null)
            return (false, "Không tìm thấy phiếu điều chỉnh hoặc phiếu gốc.");

        if (phieuDieuChinh.TrangThai != TrangThaiPhieuConstants.ChinhThuc)
            return (false, "Phiếu điều chỉnh chưa ở trạng thái Chính thức.");

        if (phieuGoc.LoId != phieuDieuChinh.LoId)
            return (false, "Phiếu điều chỉnh và phiếu gốc không thuộc cùng một lô nuôi.");

        if (phieuGoc.TrangThai == TrangThaiPhieuConstants.Huy)
            return (false, $"Phiếu gốc {phieuGoc.MaPhieu} đã bị hủy hoặc đã được điều chỉnh trước đó.");

        // Khóa hàng Lô nuôi ở mức SQL Server (Row Lock)
        await _context.Database.ExecuteSqlRawAsync(
            "SELECT LoId FROM LoNuoi WITH (UPDLOCK, ROWLOCK) WHERE LoId = {0}", phieuDieuChinh.LoId);

        // The source may have been replaced while this request waited for the batch lock.
        // Reload tracked scalars after acquiring the lock; stale RowVersion/state is not authority.
        await _context.Entry(phieuGoc).ReloadAsync();
        await _context.Entry(phieuDieuChinh).ReloadAsync();
        if (phieuGoc.TrangThai != TrangThaiPhieuConstants.ChinhThuc)
            return (false, "Phiếu gốc không còn chính thức hoặc đã được điều chỉnh bởi yêu cầu khác.");
        if (phieuDieuChinh.LoaiPhieu != LoaiPhieuConstants.DieuChinh
            || phieuDieuChinh.TrangThai != TrangThaiPhieuConstants.ChinhThuc
            || phieuDieuChinh.LoId != phieuGoc.LoId
            || phieuDieuChinh.PhieuGocId != phieuGocId)
            return (false, "Phiếu điều chỉnh không khớp phiếu gốc hoặc không còn hợp lệ.");
        var batch = await _context.LoNuois.Include(l => l.Chuongs).SingleAsync(l => l.LoId == phieuGoc.LoId);
        if (!batch.DangHoatDong) return (false, "Lô đã kết thúc; cần mở lại trước khi điều chỉnh.");
        var validationError = TicketSemantics.ValidateReplacement(phieuGoc, phieuDieuChinh,
            phieuGoc.SucChuaTaiMo ?? (batch.Chuongs.Count > 0 ? batch.TongSucChua : null));
        if (validationError != null) return (false, validationError);
        var affectedDays = phieuGoc.ChiTietGhiNhans.Concat(phieuDieuChinh.ChiTietGhiNhans)
            .Select(d => d.PhatSinhLuc.Date).Distinct().ToList();
        if (await _context.NhatKyNgays.AnyAsync(n => n.LoId == phieuGoc.LoId && affectedDays.Contains(n.Ngay) && n.ChotLuc != null))
            return (false, "Ngày gốc hoặc ngày thay thế đã chốt. Cần mở chốt trước khi điều chỉnh.");
        if (TicketSemantics.EffectiveKind(phieuGoc) == LoaiPhieuConstants.KiemDem)
        {
            var count = phieuDieuChinh.ChiTietGhiNhans.Single();
            count.SoSachTaiKiemDem = await GetStockAtTimeAsync(phieuGoc.LoId, count.PhatSinhLuc);
            count.DoiChieuLuc = count.SoCon == count.SoSachTaiKiemDem ? DateTime.Now : null;
        }
        // Tìm các bút toán của phiếu gốc chưa từng bị đảo
        var reversals = _context.SoPhatSinhs.OfType<ButToanDao>();

        var originalEntries = await _context.SoPhatSinhs.OfType<ButToanGoc>()
            .Include(s => s.ChiTiet)
            .Where(s => s.PhieuCanCuId == phieuGocId && !reversals.Any(r => r.ButToanGocId == s.ButToanId))
            .ToListAsync();

        var newEligibleDetails = phieuDieuChinh.ChiTietGhiNhans
            .Where(ct => ct.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan ||
                         ct.LoaiGhiNhan == LoaiGhiNhanConstants.Chet ||
                         ct.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan)
            .ToList();

        // Kiểm tra dòng thời gian tồn đàn sau khi đảo cũ + ghi mới
        var history = await GetLedgerHistoryAsync(phieuDieuChinh.LoId);
        var reversalMovements = originalEntries.Select(orig =>
        {
            int c = orig.ChiTietNguon?.SoCon ?? 0;
            int delta = orig.ChiTietNguon?.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan ? -c : c;
            DateTime ts = orig.ChiTietNguon?.PhatSinhLuc ?? orig.GhiSoLuc;
            return new StockMovement(ts, delta);
        });
        var newMovements = newEligibleDetails.Select(ct => new StockMovement(
            ct.PhatSinhLuc,
            ct.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan ? (ct.SoCon ?? 0) : -(ct.SoCon ?? 0)));

        var simulated = history.Select(h => new StockMovement(h.PhatSinhLuc, h.BienDong))
            .Concat(reversalMovements)
            .Concat(newMovements);

        if (!StockTimeline.IsNonNegative(simulated))
        {
            return (false, "Không thể điều chỉnh vì biến động mới làm âm số đàn tại một thời điểm phát sinh.");
        }

        // 1. Ghi các bút toán đảo cho phiếu gốc
        foreach (var orig in originalEntries)
        {
            _context.SoPhatSinhs.Add(new ButToanDao
            {
                ButToanGocId = orig.ButToanId,
                PhieuCanCuId = phieuDieuChinh.PhieuId,
                GhiSoLuc = DateTime.Now,
                PhatSinhLuc = orig.ChiTiet?.PhatSinhLuc ?? orig.GhiSoLuc
            });
        }

        // 2. Ghi các bút toán mới từ phiếu điều chỉnh
        foreach (var ct in newEligibleDetails)
        {
            _context.SoPhatSinhs.Add(new ButToanGoc
            {
                ChiTietId = ct.ChiTietId,
                PhieuCanCuId = phieuDieuChinh.PhieuId,
                GhiSoLuc = DateTime.Now
            });
        }

        // 3. Đánh dấu phiếu gốc đã được thay thế (Huy) để các truy vấn ChiTietGhiNhan (Cám, Cân mẫu...) không cộng trùng
        phieuGoc.TrangThai = TrangThaiPhieuConstants.Huy;
        var tag = $"[Đã điều chỉnh bởi {phieuDieuChinh.MaPhieu}]";
        phieuGoc.GhiChu = string.IsNullOrWhiteSpace(phieuGoc.GhiChu)
            ? tag
            : (phieuGoc.GhiChu.Contains(tag) ? phieuGoc.GhiChu : $"{phieuGoc.GhiChu} {tag}");
        if (phieuGoc.GhiChu.Length > 1000) phieuGoc.GhiChu = phieuGoc.GhiChu.Substring(0, 1000);

        // Flush status changes before querying effective feed evidence; transaction remains open.
        await _context.SaveChangesAsync();
        var journals = await _context.NhatKyNgays.Where(n => n.LoId == phieuGoc.LoId && affectedDays.Contains(n.Ngay)).ToListAsync();
        foreach (var journal in journals)
        {
            var nextDay = journal.Ngay.AddDays(1);
            journal.DaKiemTraCam = await _context.ChiTietGhiNhans.AnyAsync(d => d.PhieuNghiepVu!.LoId == phieuGoc.LoId
                && d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc && d.LoaiGhiNhan == LoaiGhiNhanConstants.Cam
                && d.SoKg > 0 && d.PhatSinhLuc >= journal.Ngay && d.PhatSinhLuc < nextDay);
        }        await AddAuditLogAsync(userId, phieuGoc.PhieuId, LichSuHanhDongConstants.Huy,
            $"Phiếu {phieuGoc.MaPhieu} được điều chỉnh thay thế bởi phiếu {phieuDieuChinh.MaPhieu} (đã đảo {originalEntries.Count} bút toán).");
        await AddAuditLogAsync(userId, phieuDieuChinh.PhieuId, LichSuHanhDongConstants.GhiSo,
            $"Áp dụng điều chỉnh từ phiếu {phieuGoc.MaPhieu}: đảo {originalEntries.Count} bút toán cũ và ghi {newEligibleDetails.Count} bút toán mới.");

        await _context.SaveChangesAsync();
        return (true, null);
    }

    public async Task AddAuditLogAsync(string userId, long? phieuId, string hanhDong, string? noiDung, string? truocJson = null, string? sauJson = null)
    {
        var log = new LichSuXuLy
        {
            NguoiDungId = userId,
            PhieuId = phieuId,
            ThoiDiem = DateTime.Now,
            HanhDong = hanhDong,
            NoiDung = noiDung,
            TruocJson = truocJson,
            SauJson = sauJson
        };
        _context.LichSuXuLys.Add(log);
    }
}
