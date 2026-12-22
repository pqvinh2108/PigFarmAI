using System.Data;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services.AiAssistant;

public sealed record AiContextBundle(
    string? SystemContext,
    List<NguonHoiDapAI> Sources,
    string? DirectAnswer = null,
    bool NeedsClarification = false);

public interface IAiFarmDataService
{
    Task<AiContextBundle> BuildContextAsync(AiScope scope, string question, CancellationToken ct);
    Task<bool> CanViewHistoryEntryAsync(AiScope scope, LichSuHoiDapAI entry, CancellationToken ct);
}

/// <summary>
/// Dịch vụ truy vấn chỉ đọc phục vụ Trợ lý AI PigFarmAI (nhóm use case 06.01 - 06.05).
/// Toàn bộ số liệu, tổng hợp, lọc trường theo vai trò và nguồn kiểm chứng được tính tại máy chủ.
/// </summary>
public sealed partial class AiFarmDataService(
    ApplicationDbContext context,
    ILivestockMetricService metricService,
    IFeedQuotaService? feedQuotaService = null) : IAiFarmDataService
{
    private const int MaxLotsInTable = 30;
    private const int MaxPendingTickets = 15;
    private const int MaxAccountRows = 40;

    public async Task<AiContextBundle> BuildContextAsync(AiScope scope, string question, CancellationToken ct)
    {
        var intent = AiQuestionAnalyzer.Analyze(question);

        if (intent.AsksForSecrets)
        {
            return new AiContextBundle(null, [],
                "Trợ lý AI không được phép truy cập hoặc cung cấp thông tin bí mật như mật khẩu, mã OTP, mã băm, token, khóa API hay chuỗi kết nối.");
        }

        if (intent.AsksToModify)
        {
            return new AiContextBundle(null, [],
                "Trợ lý AI chỉ hoạt động ở chế độ chỉ đọc (tra cứu và phân tích), không thể tạo, sửa, xóa, duyệt phiếu, khóa kỳ, gán vai trò hay thay đổi dữ liệu hệ thống. " +
                "Vui lòng thực hiện trực tiếp tại chức năng tương ứng trên thanh điều hướng theo quyền tài khoản của bạn.");
        }

        if (intent.IsClearlyOffTopic)
        {
            return new AiContextBundle(null, [],
                "Xin lỗi, PigFarmAI chỉ hỗ trợ tra cứu dữ liệu, quy trình vận hành hệ thống và tư vấn quản trị/kỹ thuật chăn nuôi heo thịt. " +
                "Bạn có thể hỏi về tồn đàn, hao hụt, FCR, ADG, phân công công việc, nhật ký ngày, phiếu chờ duyệt hoặc kinh nghiệm quản lý trang trại.");
        }

        if (scope.Mode == PhamViAIConstants.Chung)
        {
            return new AiContextBundle(null, []);
        }

        if (intent.Topics.HasFlag(AiTopic.Finance) && scope.Role == AiRole.NhanVien)
        {
            return new AiContextBundle(null, [],
                "Thông tin tài chính (doanh thu, chi phí, lợi nhuận) chỉ thuộc thẩm quyền tra cứu của Chủ trại và Quản lý theo phạm vi phân công.");
        }

        await using var snapshot = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            // Hỏi lại ngắn gọn nếu phạm vi nhiều lô nhưng câu hỏi nhắc mơ hồ "lô này / lô kia" không nêu mã lô.
            if (scope.Mode is PhamViAIConstants.HeThong or PhamViAIConstants.LoPhuTrach or PhamViAIConstants.ViecCuaToi &&
                scope.LoIds.Count > 1 &&
                AiQuestionAnalyzer.RefersToAmbiguousSingleLot(question))
            {
                var permittedLots = await context.LoNuois.AsNoTracking()
                    .Where(l => scope.LoIds.Contains(l.LoId))
                    .OrderByDescending(l => l.DangHoatDong).ThenBy(l => l.MaLo)
                    .Select(l => new { l.LoId, l.MaLo, l.DangHoatDong })
                    .ToListAsync(ct);

                var mentioned = AiQuestionAnalyzer.FindMentionedLots(
                    question, permittedLots.Select(l => (l.LoId, l.MaLo)));
                if (mentioned.Count == 0 && permittedLots.Count > 1)
                {
                    await snapshot.CommitAsync(ct);
                    var suggestions = string.Join(", ", permittedLots.Take(6).Select(l =>
                        l.DangHoatDong ? l.MaLo : $"{l.MaLo} (đã kết thúc)"));
                    var more = permittedLots.Count > 6 ? $" và {permittedLots.Count - 6} lô khác" : "";
                    return new AiContextBundle(null, [],
                        $"Bạn đang tra cứu ở phạm vi **{scope.Option.Label}** (gồm {permittedLots.Count} lô) nhưng câu hỏi chưa nêu rõ mã lô cụ thể. " +
                        $"Bạn muốn hỏi về lô nào trong các lô thuộc phạm vi của bạn: **{suggestions}**{more}? " +
                        "Hãy nêu rõ mã lô trong câu hỏi hoặc chuyển sang phạm vi **Theo 1 lô cụ thể**.",
                        NeedsClarification: true);
                }
            }

            var targeted = await TryBuildTargetedContextAsync(scope, question, intent, ct);
            AiContextBundle bundle;
            if (targeted != null)
            {
                bundle = targeted;
            }
            else if (scope.Role is AiRole.ChuTrai or AiRole.QuanLy
                     && intent.Topics.HasFlag(AiTopic.Finance)
                     && (intent.Topics & ~(AiTopic.Finance | AiTopic.Report)) == AiTopic.None)
            {
                var targetLoIds = scope.Mode == PhamViAIConstants.MotLo && scope.LoId.HasValue
                    ? new List<long> { scope.LoId.Value }
                    : scope.LoIds.ToList();
                bundle = await BuildDirectFinanceAnswerAsync(scope, targetLoIds, ct);
            }
            else
            {
                bundle = scope.Mode switch
                {
                    PhamViAIConstants.MotLo => await BuildSingleLotAsync(scope, intent, ct),
                    PhamViAIConstants.LoPhuTrach => await BuildManagerAssignedLotsAsync(scope, intent, ct),
                    PhamViAIConstants.ViecCuaToi => await BuildStaffWorkAsync(scope, intent, ct),
                    PhamViAIConstants.HeThong => await BuildOwnerSystemAsync(scope, intent, ct),
                    PhamViAIConstants.ToanTrai => await BuildLegacyFarmSummaryAsync(scope, ct),
                    _ => new AiContextBundle(null, [], "Phạm vi phân tích không được hỗ trợ.")
                };
            }

            await snapshot.CommitAsync(ct);
            return bundle;
        }
        catch
        {
            await snapshot.RollbackAsync(ct);
            throw;
        }
    }

    public Task<bool> CanViewHistoryEntryAsync(AiScope scope, LichSuHoiDapAI entry, CancellationToken ct)
    {
        if (entry.NguoiDungId != scope.UserId || entry.PhamVi != scope.Mode ||
            entry.LoId != scope.LoId || entry.KhoaQuyen != scope.AccessKey)
            return Task.FromResult(false);

        if (entry.CacNguon.Count == 0) return Task.FromResult(true);

        var permittedLots = scope.LoIds.ToHashSet();
        foreach (var source in entry.CacNguon)
        {
            if (source.LoaiNguon == LoaiNguonAIConstants.TaiKhoan && scope.Role != AiRole.ChuTrai)
                return Task.FromResult(false);
            if (source.LoaiNguon == LoaiNguonAIConstants.KyKhoa && scope.Role == AiRole.NhanVien)
                return Task.FromResult(false);
            if (source.LoId.HasValue && scope.ReadsFarmData && !permittedLots.Contains(source.LoId.Value))
                return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }

    // =========================================================================
    // 06.02 · TRA CỨU DỮ LIỆU MỘT LÔ NUÔI (MOT_LO)
    // =========================================================================
    private async Task<AiContextBundle> BuildSingleLotAsync(AiScope scope, AiQuestionIntent intent, CancellationToken ct)
    {
        if (scope.LoId is not { } loId || !scope.LoIds.Contains(loId))
            throw new InvalidOperationException("Phạm vi lô đã được kiểm tra trước khi tạo ngữ cảnh.");

        var batch = await context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .FirstOrDefaultAsync(l => l.LoId == loId, ct);
        if (batch == null) return new AiContextBundle(null, [], "Không tìm thấy lô nuôi.");

        var now = scope.ResolvedAt;
        var today = now.Date;
        var roleLabel = AiScopeCatalog.RoleTitle(scope.Role);

        var entries = await context.SoPhatSinhs.AsNoTracking()
            .Include(s => (s as ButToanGoc)!.ChiTiet)
            .Include(s => (s as ButToanDao)!.ButToanGoc).ThenInclude(d => d!.ChiTiet)
            .Where(s => s.PhieuCanCu != null && s.PhieuCanCu.LoId == batch.LoId)
            .ToListAsync(ct);

        var (moDan, chet, xuat, ton, kgXuat) = AggregateStockEntries(entries);

        var feed = await context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam &&
                        c.PhieuNghiepVu != null && c.PhieuNghiepVu.LoId == batch.LoId &&
                        c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .Select(c => new { c.PhatSinhLuc, Kg = c.SoKg ?? 0m })
            .ToListAsync(ct);
        var totalCamKg = feed.Sum(f => f.Kg);

        var moLoTicket = await context.PhieuNghiepVus.AsNoTracking()
            .Include(p => p.ChiTietGhiNhans)
            .Where(p => p.LoId == batch.LoId && p.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                        p.ChiTietGhiNhans.Any(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan))
            .OrderBy(p => p.TaoLuc)
            .FirstOrDefaultAsync(ct);

        decimal? tongKgGiong = moLoTicket?.ChiTietGhiNhans
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(c => c.SoKg);
        decimal? trongLuongGiongBinhQuan = (tongKgGiong.HasValue && moDan > 0)
            ? Math.Round(tongKgGiong.Value / moDan, 1) : null;
        DateTime? duKienXuat = moLoTicket?.DuKienLuc;

        var samples = await context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau &&
                        c.PhieuNghiepVu != null && c.PhieuNghiepVu.LoId == batch.LoId &&
                        c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc)
            .OrderByDescending(c => c.PhatSinhLuc).ThenByDescending(c => c.ChiTietId)
            .ToListAsync(ct);
        var canMauGanNhat = samples.FirstOrDefault();

        decimal? kgCanMau = (canMauGanNhat != null && canMauGanNhat.SoKg.HasValue && canMauGanNhat.SoCon > 0)
            ? Math.Round(canMauGanNhat.SoKg.Value / canMauGanNhat.SoCon.Value, 1) : null;

        var openingAt = moLoTicket?.ChiTietGhiNhans
            .Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan)
            .Select(d => (DateTime?)d.PhatSinhLuc).Min();
        int soNgayNuoi = openingAt.HasValue ? metricService.CalculateAgeInDays(openingAt.Value, today) : 0;
        var measuredDays = openingAt.HasValue && canMauGanNhat != null
            ? metricService.CalculateAgeInDays(openingAt.Value, canMauGanNhat.PhatSinhLuc) : 0;
        decimal? adg = (kgCanMau.HasValue && trongLuongGiongBinhQuan.HasValue && measuredDays > 0)
            ? metricService.CalculateAdgGramPerDay(kgCanMau.Value, trongLuongGiongBinhQuan.Value, measuredDays) : null;

        var fcr = FcrPeriod.Calculate(batch.DangHoatDong, entries, feed.Select(f => (f.PhatSinhLuc, f.Kg)),
            samples.FirstOrDefault(c => c.SoCon > 0 && c.SoKg > 0));
        decimal tyLeHaoHut = (decimal)metricService.CalculateMortalityRatePercent(moDan, chet);

        var sb = new StringBuilder();
        sb.AppendLine($"[HỒ SƠ THỰC TẾ LÔ {batch.MaLo}] (Người hỏi: {roleLabel} | Thời điểm tra cứu: {now:dd/MM/yyyy HH:mm})");
        sb.AppendLine($"- Chuồng: {batch.MaCacChuong} - {batch.TenCacChuong} (Sức chứa: {batch.TongSucChua} con)");
        sb.AppendLine($"- Trạng thái: {(batch.DangHoatDong ? "Đang nuôi" : "Đã kết thúc")} | Số ngày từ lúc mở đàn: {soNgayNuoi} ngày");
        sb.AppendLine($"- Mở đàn: {moDan} con | Khối lượng giống BQ: {(trongLuongGiongBinhQuan is { } weight ? $"{weight:0.0} kg/con" : "Chưa có dữ liệu")}");
        sb.AppendLine($"- Tồn đàn hiện tại: {ton} con | Đã xuất bán: {xuat} con ({kgXuat:N1} kg) | Heo chết: {chet} con (Hao hụt: {tyLeHaoHut}%)");
        sb.AppendLine($"- Cám tiêu thụ lũy kế: {totalCamKg:N1} kg");
        sb.AppendLine($"- Cân mẫu gần nhất: {(kgCanMau.HasValue ? $"{kgCanMau:0.0} kg/con (Ngày {canMauGanNhat?.PhatSinhLuc:dd/MM/yyyy})" : "Chưa có đợt cân mẫu")}");
        sb.AppendLine($"- Tốc độ tăng trọng bình quân ngày (ADG): {(adg.HasValue ? $"+{adg:0} g/ngày" : "Chưa đủ dữ liệu")}");
        sb.AppendLine("- Cơ sở trọng lượng: " + (kgCanMau.HasValue ? "Cân mẫu ghi nhận gần nhất; không phải phép cân toàn đàn hôm nay." : "Chưa có số cân mẫu thực tế."));
        if (scope.Role != AiRole.NhanVien)
        {
            sb.AppendLine(fcr == null ? "- FCR: Chưa đủ dữ liệu" :
                $"- FCR {(fcr.IsFinal ? "cuối lứa" : "đến mốc cân")} {fcr.Through:dd/MM/yyyy HH:mm}: {fcr.Value:0.00} kg cám/kg tăng trọng");
        }
        if (duKienXuat.HasValue)
        {
            int days = (int)(duKienXuat.Value.Date - today).TotalDays;
            sb.AppendLine($"- Dự kiến xuất chuồng: {duKienXuat:dd/MM/yyyy} ({(days < 0 ? $"ĐÃ QUÁ HẠN {Math.Abs(days)} NGÀY" : (days <= 7 ? $"SẮP ĐẾN HẠN: Còn {days} ngày" : $"Còn {days} ngày"))})");
        }
        if (tyLeHaoHut > 3.0m)
            sb.AppendLine($"[CẢNH BÁO NGUY HIỂM]: Tỷ lệ chết {tyLeHaoHut}% vượt ngưỡng an toàn (3.0%).");

        var sources = await BuildOfficialTicketSourcesAsync(scope, includeWeighing: true, ct);

        // Phân công
        if (intent.Topics.HasFlag(AiTopic.Assignment) || intent.Topics.HasFlag(AiTopic.Report))
        {
            var assignments = await LoadAssignmentsAsync([batch.LoId], now,
                onlyUserId: scope.Role == AiRole.NhanVien ? scope.UserId : null, ct);
            AppendLotAssignments(sb, batch.MaLo, assignments, now, scope.Role == AiRole.NhanVien);
            foreach (var a in assignments.Where(a => a.IsActive).Take(3))
            {
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.PhanCong,
                    LoId = batch.LoId, MaLoKhiTraLoi = batch.MaLo, Ngay = a.TuLuc.Date,
                    Nguon = $"Phân công ({a.RoleName})", MaThamChieu = $"PC-{a.PhanCongId}",
                    PhamViKhiTraLoi = $"{a.HoTen} · từ {a.TuLuc:dd/MM/yyyy}",
                    TrangThaiPhieuKhiTraLoi = "Đang hiệu lực", TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
                });
            }
        }

        // Nhật ký ngày
        if (intent.Topics.HasFlag(AiTopic.Journal) || intent.Topics.HasFlag(AiTopic.Report))
        {
            var todayJournal = await context.NhatKyNgays.AsNoTracking()
                .FirstOrDefaultAsync(n => n.LoId == batch.LoId && n.Ngay == today, ct);
            var openRecentCount = await context.NhatKyNgays.AsNoTracking()
                .CountAsync(n => n.LoId == batch.LoId && n.Ngay >= today.AddDays(-7) && n.Ngay <= today && n.ChotLuc == null, ct);
            AppendJournalSummary(sb, today, todayJournal, openRecentCount);
            sources.Add(new NguonHoiDapAI
            {
                ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.NhatKy,
                LoId = batch.LoId, MaLoKhiTraLoi = batch.MaLo, Ngay = today,
                Nguon = "Nhật ký ngày", MaThamChieu = todayJournal != null ? $"NK-{todayJournal.NhatKyId}" : $"NK-{batch.MaLo}-{today:yyyyMMdd}",
                TrangThaiPhieuKhiTraLoi = todayJournal == null ? "Chưa có nhật ký" : (todayJournal.ChotLuc.HasValue ? "Đã chốt" : "Chưa chốt"),
                TrangThaiNhatKyKhiTraLoi = todayJournal == null ? "Chưa có nhật ký" : (todayJournal.ChotLuc.HasValue ? "Đã chốt" : "Chưa chốt")
            });
        }

        // Phiếu chờ duyệt / trả lại / nháp
        if (intent.Topics.HasFlag(AiTopic.Tickets) || intent.Topics.HasFlag(AiTopic.Journal) || intent.Topics.HasFlag(AiTopic.Report))
        {
            var ticketQuery = context.PhieuNghiepVus.AsNoTracking()
                .Include(p => p.NguoiLap)
                .Where(p => p.LoId == batch.LoId &&
                            (p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan ||
                             p.TrangThai == TrangThaiPhieuConstants.TraLai ||
                             p.TrangThai == TrangThaiPhieuConstants.Nhap));
            if (scope.Role == AiRole.NhanVien)
                ticketQuery = ticketQuery.Where(p => p.NguoiLapId == scope.UserId);

            var counts = await ticketQuery.GroupBy(p => p.TrangThai)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Status, g => g.Count, ct);
            var openTickets = await ticketQuery.OrderByDescending(p => p.TaoLuc).ThenByDescending(p => p.PhieuId).Take(5).ToListAsync(ct);
            sb.AppendLine($"- Phiếu chưa chính thức ({(scope.Role == AiRole.NhanVien ? "do bạn lập" : "của lô")}): " +
                          $"{counts.GetValueOrDefault(TrangThaiPhieuConstants.ChoXacNhan)} chờ xác nhận, " +
                          $"{counts.GetValueOrDefault(TrangThaiPhieuConstants.TraLai)} bị trả lại, " +
                          $"{counts.GetValueOrDefault(TrangThaiPhieuConstants.Nhap)} bản nháp. Hiển thị {openTickets.Count}/{counts.Values.Sum()} phiếu.");
            foreach (var t in openTickets)
            {
                var statusText = TicketStatusLabel(t.TrangThai);
                sb.AppendLine($"  * {t.MaPhieu} ({TicketTypeLabel(t.LoaiPhieu)}) | Trạng thái: {statusText} | Người lập: {DisplayName(t.NguoiLap)} | Lập lúc: {t.TaoLuc:dd/MM/yyyy HH:mm}");
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.Phieu,
                    LoId = batch.LoId, MaLoKhiTraLoi = batch.MaLo, Ngay = t.TaoLuc.Date,
                    Nguon = TicketTypeLabel(t.LoaiPhieu), PhieuId = t.PhieuId, MaPhieuKhiTraLoi = t.MaPhieu,
                    TrangThaiPhieuKhiTraLoi = statusText, TrangThaiNhatKyKhiTraLoi = "Chưa chốt"
                });
            }
        }

        // Kế hoạch cám tháng hiện tại
        if (intent.Topics.HasFlag(AiTopic.Feed) || intent.Topics.HasFlag(AiTopic.Report))
        {
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var monthFeedKg = feed.Where(f => f.PhatSinhLuc >= monthStart && f.PhatSinhLuc < monthStart.AddMonths(1)).Sum(f => f.Kg);
            var plan = await context.KeHoachCams.AsNoTracking().Include(k => k.CacTuan)
                .FirstOrDefaultAsync(k => k.LoId == batch.LoId && k.Thang == monthStart, ct);
            if (scope.Role == AiRole.NhanVien)
            {
                sb.AppendLine($"- Cám đã cấp trong tháng {today:MM/yyyy}: {monthFeedKg:N1} kg.");
                if (plan != null && feedQuotaService != null)
                {
                    var quota = await feedQuotaService.GetMonthlyQuotaAsync(batch.LoId, today.Year, today.Month);
                    var fallback = metricService.CalculateSuggestedDailyFeedKg(ton, soNgayNuoi);
                    var cmd = feedQuotaService.ComputeDailyCommand(quota, today, ton, fallback);
                    sb.AppendLine($"- Lệnh cấp cám hôm nay (Tuần {cmd.WeekNumber}): {cmd.DailyCommandKg:N1} kg ({(cmd.IsFromWeeklyPlan ? "theo phân bổ tuần" : "gợi ý tiêu chuẩn")}).");
                }
            }
            else if (plan != null)
            {
                var weeksText = string.Join(", ", plan.CacTuan.OrderBy(t => t.TuanSo).Select(t => $"T{t.TuanSo}: {t.SoKg:N1} kg"));
                sb.AppendLine($"- Kế hoạch cám tháng {today:MM/yyyy}: Định mức {plan.QuotaKg:N1} kg | Đã cấp thực tế: {monthFeedKg:N1} kg | Phân bổ tuần: {(string.IsNullOrEmpty(weeksText) ? "Chưa phân bổ" : weeksText)}.");
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.KeHoachCam,
                    LoId = batch.LoId, MaLoKhiTraLoi = batch.MaLo, Ngay = monthStart,
                    Nguon = "Kế hoạch cám", MaThamChieu = $"KHC-{batch.MaLo}-{today:yyyyMM}",
                    PhamViKhiTraLoi = $"Tháng {today:MM/yyyy} · Định mức {plan.QuotaKg:N1} kg",
                    TrangThaiPhieuKhiTraLoi = plan.CacTuan.Count > 0 ? "Đã phân bổ tuần" : "Đã cấp định mức tháng",
                    TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
                });
            }
            else
            {
                sb.AppendLine($"- Kế hoạch cám tháng {today:MM/yyyy}: Chưa thiết lập định mức tháng | Đã cấp thực tế: {monthFeedKg:N1} kg.");
            }
        }

        // Kỳ khóa (chỉ Chủ trại và Quản lý)
        if (scope.Role != AiRole.NhanVien && (intent.Topics.HasFlag(AiTopic.Locks) || intent.Topics.HasFlag(AiTopic.Report)))
        {
            var locks = await context.KyKhoas.AsNoTracking()
                .Include(k => k.NguoiKhoa)
                .Where(k => k.LoId == batch.LoId)
                .OrderByDescending(k => k.Thang).Take(6).ToListAsync(ct);
            if (locks.Count == 0)
                sb.AppendLine("- Kỳ khóa: Chưa có tháng nào bị khóa.");
            else
            {
                sb.AppendLine($"- Kỳ khóa ({locks.Count} kỳ gần nhất): " +
                              string.Join("; ", locks.Select(k => $"Tháng {k.Thang:MM/yyyy} (khóa lúc {k.KhoaLuc:dd/MM/yyyy} bởi {DisplayName(k.NguoiKhoa)})")));
                var latest = locks[0];
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.KyKhoa,
                    LoId = batch.LoId, MaLoKhiTraLoi = batch.MaLo, Ngay = latest.Thang,
                    Nguon = "Kỳ khóa", MaThamChieu = $"KK-{latest.KyId}",
                    PhamViKhiTraLoi = $"Tháng {latest.Thang:MM/yyyy}",
                    TrangThaiPhieuKhiTraLoi = "Đã khóa kỳ", TrangThaiNhatKyKhiTraLoi = "Đã khóa kỳ"
                });
            }
        }

        if (scope.Role is AiRole.ChuTrai or AiRole.QuanLy)
        {
            await AppendFinanceContextAsync(sb, scope, [batch.LoId], ct);
        }

        if (sources.Count == 0)
            return new AiContextBundle(null, [], "Chưa có nguồn số liệu chính thức trong phạm vi đã chọn.");

        return new AiContextBundle(sb.ToString(), sources);
    }

    // =========================================================================
    // 06.03 · TỔNG HỢP CÁC LÔ PHỤ TRÁCH (QUẢN LÝ - LO_PHU_TRACH)
    // =========================================================================
    private async Task<AiContextBundle> BuildManagerAssignedLotsAsync(AiScope scope, AiQuestionIntent intent, CancellationToken ct)
    {
        if (scope.LoIds.Count == 0)
        {
            return new AiContextBundle(null, [],
                "Hiện tại bạn chưa có lô nuôi nào đang có phân công hiệu lực. Để xem lịch sử lô đã kết thúc phân công, hãy chuyển sang phạm vi \"Theo 1 lô cụ thể\".");
        }

        return await BuildMultiLotReportAsync(scope, intent, includeEndedLots: true, includeAccounts: false,
            headerTitle: "TỔNG HỢP CÁC LÔ ĐANG PHỤ TRÁCH (QUẢN LÝ)", ct);
    }

    // =========================================================================
    // 06.04 · CÔNG VIỆC ĐƯỢC GIAO (NHÂN VIÊN - VIEC_CUA_TOI)
    // =========================================================================
    private async Task<AiContextBundle> BuildStaffWorkAsync(AiScope scope, AiQuestionIntent intent, CancellationToken ct)
    {
        if (scope.LoIds.Count == 0)
        {
            return new AiContextBundle(null, [],
                "Bạn hiện chưa có phân công nào đang hiệu lực. Vui lòng liên hệ Quản lý để kiểm tra lịch phân công.");
        }

        var now = scope.ResolvedAt;
        var today = now.Date;
        var batches = await context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Where(l => scope.LoIds.Contains(l.LoId))
            .OrderBy(l => l.MaLo)
            .ToListAsync(ct);

        var myAssignments = await context.PhanCongs.AsNoTracking()
            .Where(p => p.NguoiDungId == scope.UserId && scope.LoIds.Contains(p.LoId) &&
                        p.TuLuc <= now && (p.DenLuc == null || p.DenLuc > now))
            .ToListAsync(ct);

        var entries = await context.SoPhatSinhs.AsNoTracking()
            .Include(s => s.PhieuCanCu)
            .Include(s => (s as ButToanGoc)!.ChiTiet)
            .Include(s => (s as ButToanDao)!.ButToanGoc).ThenInclude(d => d!.ChiTiet)
            .Where(s => s.PhieuCanCu != null && scope.LoIds.Contains(s.PhieuCanCu.LoId))
            .ToListAsync(ct);
        var entriesByLo = entries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

        var todayJournals = await context.NhatKyNgays.AsNoTracking()
            .Where(n => scope.LoIds.Contains(n.LoId) && n.Ngay == today)
            .ToDictionaryAsync(n => n.LoId, ct);

        var unclosedJournals = await context.NhatKyNgays.AsNoTracking()
            .Where(n => scope.LoIds.Contains(n.LoId) && n.Ngay >= today.AddDays(-7) && n.Ngay < today && n.ChotLuc == null)
            .OrderByDescending(n => n.Ngay)
            .ToListAsync(ct);

        var myTickets = await context.PhieuNghiepVus.AsNoTracking()
            .Include(p => p.LoNuoi)
            .Where(p => scope.LoIds.Contains(p.LoId) && p.NguoiLapId == scope.UserId)
            .OrderByDescending(p => p.TaoLuc)
            .Take(20)
            .ToListAsync(ct);

        var todayFeed = await context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam &&
                        c.PhieuNghiepVu != null && scope.LoIds.Contains(c.PhieuNghiepVu.LoId) &&
                        c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                        c.PhatSinhLuc >= today && c.PhatSinhLuc < today.AddDays(1))
            .GroupBy(c => c.PhieuNghiepVu!.LoId)
            .Select(g => new { LoId = g.Key, Kg = g.Sum(c => c.SoKg ?? 0m) })
            .ToDictionaryAsync(x => x.LoId, x => x.Kg, ct);

        var sb = new StringBuilder();
        sb.AppendLine($"[CÔNG VIỆC ĐƯỢC GIAO CỦA BẠN] (Vai trò: Nhân viên | Thời điểm: {now:dd/MM/yyyy HH:mm})");
        sb.AppendLine($"- Số lô đang được phân công: {batches.Count} lô");

        List<NguonHoiDapAI> sources = [];
        sources.Add(new NguonHoiDapAI
        {
            ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.TongHop,
            Ngay = today, Nguon = "Công việc được giao",
            PhamViKhiTraLoi = $"{batches.Count} lô đang phân công · Ngày {today:dd/MM/yyyy}",
            TrangThaiPhieuKhiTraLoi = "Đang hiệu lực", TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
        });

        sb.AppendLine("\n1. PHÂN CÔNG & MỤC KIỂM TRA HÔM NAY:");
        foreach (var b in batches)
        {
            var pc = myAssignments.FirstOrDefault(p => p.LoId == b.LoId);
            entriesByLo.TryGetValue(b.LoId, out var bEntries);
            var (mo, chet, _, ton, _) = AggregateStockEntries(bEntries ?? []);
            todayJournals.TryGetValue(b.LoId, out var nk);
            todayFeed.TryGetValue(b.LoId, out var feedTodayKg);

            var missing = new List<string>();
            if (nk == null || !nk.DaKiemTraCam) missing.Add("Kiểm tra cám");
            if (nk == null || !nk.DaKiemTraChet) missing.Add("Kiểm tra heo chết");
            if (nk == null || !nk.DaKiemTraQuanSat) missing.Add("Quan sát đàn");
            var journalStatus = nk == null ? "Chưa tạo nhật ký hôm nay"
                : nk.ChotLuc.HasValue ? $"Đã chốt lúc {nk.ChotLuc:HH:mm}"
                : "Chưa chốt";

            sb.AppendLine($"- Lô {b.MaLo} ({b.TenCacChuong}) | Từ {pc?.TuLuc:dd/MM/yyyy} | Tồn đàn: {ton} con (chết lũy kế: {chet}/{mo}) | Cám hôm nay: {feedTodayKg:N1} kg");
            sb.AppendLine($"  * Nhật ký {today:dd/MM/yyyy}: {journalStatus} | Mục kiểm tra còn thiếu: {(missing.Count == 0 ? "Không (đủ 3 cờ)" : string.Join(", ", missing))}");

            if (pc != null)
            {
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.PhanCong,
                    LoId = b.LoId, MaLoKhiTraLoi = b.MaLo, Ngay = pc.TuLuc.Date,
                    Nguon = "Phân công của tôi", MaThamChieu = $"PC-{pc.PhanCongId}",
                    TrangThaiPhieuKhiTraLoi = "Đang hiệu lực", TrangThaiNhatKyKhiTraLoi = nk?.ChotLuc != null ? "Đã chốt" : (nk != null ? "Chưa chốt" : "Chưa có nhật ký")
                });
            }
        }

        if (unclosedJournals.Count > 0)
        {
            sb.AppendLine($"\n2. NHẬT KÝ 7 NGÀY GẦN ĐÂY CHƯA CHỐT ({unclosedJournals.Count} ngày):");
            var batchMap = batches.ToDictionary(b => b.LoId, b => b.MaLo);
            foreach (var nk in unclosedJournals.Take(10))
            {
                var maLo = batchMap.GetValueOrDefault(nk.LoId, $"Lô #{nk.LoId}");
                sb.AppendLine($"- {maLo} · Ngày {nk.Ngay:dd/MM/yyyy}: Cám={(nk.DaKiemTraCam ? "Xong" : "Thiếu")}, Chết={(nk.DaKiemTraChet ? "Xong" : "Thiếu")}, Quan sát={(nk.DaKiemTraQuanSat ? "Xong" : "Thiếu")}");
            }
        }
        else
        {
            sb.AppendLine("\n2. NHẬT KÝ 7 NGÀY GẦN ĐÂY CHƯA CHỐT: Không có (0 ngày).");
        }

        var openMine = myTickets.Where(t => t.TrangThai is TrangThaiPhieuConstants.ChoXacNhan or TrangThaiPhieuConstants.TraLai or TrangThaiPhieuConstants.Nhap).ToList();
        sb.AppendLine($"\n3. PHIẾU DO BẠN LẬP TRONG CÁC LÔ ĐANG PHỤ TRÁCH (gần nhất {myTickets.Count} phiếu, đang xử lý: {openMine.Count}):");
        if (myTickets.Count == 0)
        {
            sb.AppendLine("- Chưa có phiếu nào do bạn lập trong các lô này.");
        }
        else
        {
            foreach (var t in myTickets.Take(10))
            {
                var statusText = TicketStatusLabel(t.TrangThai);
                sb.AppendLine($"- {t.MaPhieu} | Lô {t.LoNuoi?.MaLo} | {TicketTypeLabel(t.LoaiPhieu)} | Trạng thái: {statusText} | Lập lúc: {t.TaoLuc:dd/MM/yyyy HH:mm}");
                if (sources.Count < 12)
                {
                    sources.Add(new NguonHoiDapAI
                    {
                        ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.Phieu,
                        LoId = t.LoId, MaLoKhiTraLoi = t.LoNuoi?.MaLo ?? "", Ngay = t.TaoLuc.Date,
                        Nguon = TicketTypeLabel(t.LoaiPhieu), PhieuId = t.PhieuId, MaPhieuKhiTraLoi = t.MaPhieu,
                        TrangThaiPhieuKhiTraLoi = statusText, TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
                    });
                }
            }
        }

        return new AiContextBundle(sb.ToString(), sources);
    }

    // =========================================================================
    // 06.05 · TRA CỨU DỮ LIỆU TOÀN HỆ THỐNG (CHỦ TRẠI - HE_THONG)
    // =========================================================================
    private async Task<AiContextBundle> BuildOwnerSystemAsync(AiScope scope, AiQuestionIntent intent, CancellationToken ct)
    {
        return await BuildMultiLotReportAsync(scope, intent, includeEndedLots: true, includeAccounts: true,
            headerTitle: "DỮ LIỆU TOÀN HỆ THỐNG (CHỦ TRẠI)", ct);
    }

    // =========================================================================
    // DÙNG CHUNG CHO 06.03 (QUẢN LÝ) VÀ 06.05 (CHỦ TRẠI)
    // =========================================================================
    private async Task<AiContextBundle> BuildMultiLotReportAsync(
        AiScope scope, AiQuestionIntent intent, bool includeEndedLots, bool includeAccounts,
        string headerTitle, CancellationToken ct)
    {
        var now = scope.ResolvedAt;
        var today = now.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1);

        var batchesQuery = context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Where(l => scope.LoIds.Contains(l.LoId));
        if (!includeEndedLots) batchesQuery = batchesQuery.Where(l => l.DangHoatDong);

        var batches = await batchesQuery
            .OrderByDescending(l => l.DangHoatDong)
            .ThenByDescending(l => l.NgayTao)
            .ToListAsync(ct);

        var loIds = batches.Select(b => b.LoId).ToList();
        var entries = loIds.Count == 0 ? [] : await context.SoPhatSinhs.AsNoTracking()
            .Include(s => s.PhieuCanCu)
            .Include(s => (s as ButToanGoc)!.ChiTiet)
            .Include(s => (s as ButToanDao)!.ButToanGoc).ThenInclude(d => d!.ChiTiet)
            .Where(s => s.PhieuCanCu != null && loIds.Contains(s.PhieuCanCu.LoId))
            .ToListAsync(ct);
        var entriesByLo = entries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

        var feedByLo = loIds.Count == 0 ? new Dictionary<long, (decimal Total, decimal Month)>() :
            (await context.ChiTietGhiNhans.AsNoTracking()
                .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam &&
                            c.PhieuNghiepVu != null &&
                            c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                            loIds.Contains(c.PhieuNghiepVu.LoId))
                .Select(c => new { c.PhieuNghiepVu!.LoId, c.PhatSinhLuc, Kg = c.SoKg ?? 0m })
                .ToListAsync(ct))
            .GroupBy(x => x.LoId)
            .ToDictionary(g => g.Key, g => (
                Total: g.Sum(x => x.Kg),
                Month: g.Where(x => x.PhatSinhLuc >= monthStart && x.PhatSinhLuc < monthStart.AddMonths(1)).Sum(x => x.Kg)));

        var assignments = loIds.Count == 0 ? [] : await LoadAssignmentsAsync(loIds, now, onlyUserId: null, ct);
        var activeAssignByLo = assignments.Where(a => a.IsActive)
            .GroupBy(a => a.LoId).ToDictionary(g => g.Key, g => g.ToList());

        var pendingTickets = loIds.Count == 0 ? [] : await context.PhieuNghiepVus.AsNoTracking()
            .Include(p => p.LoNuoi)
            .Include(p => p.NguoiLap)
            .Where(p => loIds.Contains(p.LoId) &&
                        (p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan || p.TrangThai == TrangThaiPhieuConstants.TraLai))
            .OrderByDescending(p => p.TaoLuc)
            .ToListAsync(ct);
        var pendingCountByLo = pendingTickets
            .Where(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)
            .GroupBy(p => p.LoId).ToDictionary(g => g.Key, g => g.Count());

        var todayJournals = loIds.Count == 0 ? new Dictionary<long, NhatKyNgay>() :
            await context.NhatKyNgays.AsNoTracking()
                .Where(n => loIds.Contains(n.LoId) && n.Ngay == today)
                .ToDictionaryAsync(n => n.LoId, ct);

        int activeCount = batches.Count(b => b.DangHoatDong);
        int endedCount = batches.Count - activeCount;
        int tongMo = 0, tongChet = 0, tongXuat = 0, tongTon = 0;
        decimal tongCam = 0m;
        var alerts = new List<string>();
        var lotRows = new List<string>();

        foreach (var b in batches)
        {
            entriesByLo.TryGetValue(b.LoId, out var bEntries);
            var (mo, chet, xuat, ton, _) = AggregateStockEntries(bEntries ?? []);
            var (camTotal, _) = feedByLo.GetValueOrDefault(b.LoId);
            tongMo += mo; tongChet += chet; tongXuat += xuat; tongTon += ton; tongCam += camTotal;

            decimal haoHut = mo > 0 ? Math.Round((decimal)chet / mo * 100m, 1) : 0m;
            if (b.DangHoatDong && mo > 0 && haoHut > 3.0m)
                alerts.Add($"Lô {b.MaLo}: hao hụt {haoHut}% ({chet}/{mo} con)");

            if (lotRows.Count < MaxLotsInTable)
            {
                activeAssignByLo.TryGetValue(b.LoId, out var lotAssigns);
                var managers = lotAssigns?.Where(a => a.RoleCode == AppRoles.QuanLy).Select(a => a.HoTen).Distinct().ToList() ?? [];
                var staffs = lotAssigns?.Where(a => a.RoleCode == AppRoles.NhanVien).Select(a => a.HoTen).Distinct().ToList() ?? [];
                var pending = pendingCountByLo.GetValueOrDefault(b.LoId);
                todayJournals.TryGetValue(b.LoId, out var nk);
                var nkText = nk == null ? "Chưa có" : (nk.ChotLuc.HasValue ? "Đã chốt" : "Chưa chốt");

                lotRows.Add($"| {b.MaLo} | {(b.DangHoatDong ? "Đang nuôi" : "Đã kết thúc")} | {b.MaCacChuong} | " +
                            $"{(managers.Count == 0 ? "Chưa phân công" : string.Join(", ", managers))} | " +
                            $"{(staffs.Count == 0 ? "Chưa phân công" : string.Join(", ", staffs))} | " +
                            $"{ton:N0} | {haoHut:0.0}% | {camTotal:N1} | {pending} | {nkText} |");
            }
        }

        double tyLeSong = tongMo > 0 ? Math.Round(100d * (tongTon + tongXuat) / tongMo, 1) : 0;
        var sb = new StringBuilder();
        sb.AppendLine($"[{headerTitle}] (Người hỏi: {AiScopeCatalog.RoleTitle(scope.Role)} | Thời điểm tra cứu: {now:dd/MM/yyyy HH:mm})");
        sb.AppendLine($"- Tổng số lô trong phạm vi: {batches.Count} lô ({activeCount} đang nuôi, {endedCount} đã kết thúc)");
        sb.AppendLine($"- Tổng tồn đàn: {tongTon:N0} con | Đã mở đàn: {tongMo:N0} con | Đã xuất bán: {tongXuat:N0} con | Heo chết: {tongChet:N0} con (Tỉ lệ sống: {tyLeSong:0.0}%)");
        sb.AppendLine($"- Tổng lượng cám tiêu thụ: {tongCam:N1} kg");
        sb.AppendLine($"- Tổng phiếu chờ xác nhận: {pendingTickets.Count(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan)} | Phiếu bị trả lại: {pendingTickets.Count(p => p.TrangThai == TrangThaiPhieuConstants.TraLai)}");

        if (alerts.Count > 0)
        {
            sb.AppendLine("- CẢNH BÁO HAO HỤT > 3%:");
            foreach (var a in alerts) sb.AppendLine($"  * {a}");
        }

        if (lotRows.Count > 0)
        {
            sb.AppendLine($"\nBẢNG CHI TIẾT CÁC LÔ (hiển thị {lotRows.Count}/{batches.Count} lô):");
            sb.AppendLine("| Mã lô | Trạng thái | Chuồng | Quản lý | Nhân viên | Tồn đàn | Hao hụt | Cám (kg) | Phiếu chờ duyệt | Nhật ký hôm nay |");
            sb.AppendLine("|---|---|---|---|---|---:|---:|---:|---:|---|");
            foreach (var row in lotRows) sb.AppendLine(row);
        }

        if (scope.Role == AiRole.ChuTrai && scope.Mode == PhamViAIConstants.HeThong)
        {
            var allBarns = await context.Chuongs.AsNoTracking()
                .Include(c => c.LoNuois)
                .OrderBy(c => c.MaChuong)
                .ToListAsync(ct);
            int activeBarns = allBarns.Count(c => c.DangHoatDong);
            sb.AppendLine($"\nDANH MỤC CHUỒNG NUÔI TOÀN TRẠI (tổng {allBarns.Count} chuồng: {activeBarns} đang hoạt động, {allBarns.Count - activeBarns} ngừng hoạt động; hiển thị {Math.Min(40, allBarns.Count)}/{allBarns.Count}):");
            sb.AppendLine("| Mã chuồng | Tên chuồng | Sức chứa | Trạng thái | Lô đang nuôi | Lô đã kết thúc |");
            sb.AppendLine("|---|---|---:|---|---|---|");
            foreach (var c in allBarns.Take(40))
            {
                var activeLotCodes = c.LoNuois.Where(l => l.DangHoatDong).Select(l => l.MaLo).OrderBy(m => m).ToList();
                var endedLotCodes = c.LoNuois.Where(l => !l.DangHoatDong).Select(l => l.MaLo).OrderBy(m => m).ToList();
                sb.AppendLine($"| {c.MaChuong} | {c.TenChuong} | {c.SucChua:N0} | {(c.DangHoatDong ? "Hoạt động" : "Ngừng")} | " +
                              $"{(activeLotCodes.Count == 0 ? "Trống" : string.Join(", ", activeLotCodes))} | " +
                              $"{(endedLotCodes.Count == 0 ? "Không" : string.Join(", ", endedLotCodes))} |");
            }
        }

        List<NguonHoiDapAI> sources = [];
        sources.Add(new NguonHoiDapAI
        {
            ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.TongHop,
            Ngay = today, Nguon = scope.Role == AiRole.ChuTrai ? "Tổng hợp toàn hệ thống" : "Tổng hợp lô phụ trách",
            PhamViKhiTraLoi = $"{batches.Count} lô ({activeCount} đang nuôi, {endedCount} đã kết thúc) · {now:dd/MM/yyyy HH:mm}",
            TrangThaiPhieuKhiTraLoi = "Chính thức",
            TrangThaiNhatKyKhiTraLoi = todayJournals.Values.Any(n => !n.ChotLuc.HasValue) || activeCount > todayJournals.Count ? "Một số lô chưa chốt hôm nay" : "Đã chốt"
        });

        // Danh sách phiếu chờ duyệt
        var allPending = pendingTickets.Where(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan).ToList();
        var pendingOnly = allPending.Take(MaxPendingTickets).ToList();
        if (pendingOnly.Count > 0)
        {
            sb.AppendLine($"\nPHIẾU CHỜ XÁC NHẬN (hiển thị {pendingOnly.Count}/{allPending.Count} phiếu):");
            foreach (var p in pendingOnly)
            {
                sb.AppendLine($"- {p.MaPhieu} | Lô {p.LoNuoi?.MaLo} | {TicketTypeLabel(p.LoaiPhieu)} | Người lập: {DisplayName(p.NguoiLap)} | Lập lúc: {p.TaoLuc:dd/MM/yyyy HH:mm}");
                if (sources.Count < 10)
                {
                    sources.Add(new NguonHoiDapAI
                    {
                        ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.Phieu,
                        LoId = p.LoId, MaLoKhiTraLoi = p.LoNuoi?.MaLo ?? "", Ngay = p.TaoLuc.Date,
                        Nguon = TicketTypeLabel(p.LoaiPhieu), PhieuId = p.PhieuId, MaPhieuKhiTraLoi = p.MaPhieu,
                        TrangThaiPhieuKhiTraLoi = "Chờ xác nhận", TrangThaiNhatKyKhiTraLoi = "Chưa chốt"
                    });
                }
            }
        }

        // Lịch sử bàn giao phân công gần nhất (nếu hỏi phân công)
        if (intent.Topics.HasFlag(AiTopic.Assignment))
        {
            var handovers = assignments.Where(a => !a.IsActive).OrderByDescending(a => a.DenLuc).Take(10).ToList();
            if (handovers.Count > 0)
            {
                sb.AppendLine("\nLỊCH SỬ BÀN GIAO PHÂN CÔNG GẦN ĐÂY:");
                foreach (var h in handovers)
                    sb.AppendLine($"- Lô {h.MaLo} | {h.HoTen} ({h.RoleName}) | Từ {h.TuLuc:dd/MM/yyyy} đến {h.DenLuc:dd/MM/yyyy}");
            }
        }

        // Kỳ khóa & Kế hoạch cám tháng hiện tại
        if (intent.Topics.HasFlag(AiTopic.Locks) || intent.Topics.HasFlag(AiTopic.Feed) || intent.Topics.HasFlag(AiTopic.Report))
        {
            var monthLocks = loIds.Count == 0 ? [] : await context.KyKhoas.AsNoTracking()
                .Include(k => k.LoNuoi)
                .Where(k => loIds.Contains(k.LoId) && k.Thang >= monthStart.AddMonths(-2))
                .OrderByDescending(k => k.Thang).Take(20).ToListAsync(ct);

            sb.AppendLine($"\nKỲ KHÓA GẦN ĐÂY ({monthLocks.Count} bản ghi trong 3 tháng gần nhất):");
            if (monthLocks.Count == 0) sb.AppendLine("- Chưa có kỳ nào bị khóa trong 3 tháng gần nhất.");
            else
            {
                foreach (var k in monthLocks.Take(10))
                    sb.AppendLine($"- Lô {k.LoNuoi?.MaLo} | Tháng {k.Thang:MM/yyyy} | Khóa lúc {k.KhoaLuc:dd/MM/yyyy}");
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.KyKhoa,
                    LoId = monthLocks[0].LoId, MaLoKhiTraLoi = monthLocks[0].LoNuoi?.MaLo, Ngay = monthLocks[0].Thang,
                    Nguon = "Kỳ khóa", MaThamChieu = $"KK-{monthLocks[0].KyId}",
                    PhamViKhiTraLoi = $"{monthLocks.Count} kỳ đã khóa",
                    TrangThaiPhieuKhiTraLoi = "Đã khóa kỳ", TrangThaiNhatKyKhiTraLoi = "Đã khóa kỳ"
                });
            }

            var feedPlans = loIds.Count == 0 ? [] : await context.KeHoachCams.AsNoTracking()
                .Include(k => k.LoNuoi).Include(k => k.CacTuan)
                .Where(k => loIds.Contains(k.LoId) && k.Thang == monthStart)
                .ToListAsync(ct);

            sb.AppendLine($"\nKẾ HOẠCH CÁM THÁNG {today:MM/yyyy} ({feedPlans.Count} lô đã cấp định mức):");
            if (feedPlans.Count == 0) sb.AppendLine("- Chưa có lô nào được cấp định mức cám tháng này.");
            else
            {
                foreach (var p in feedPlans.Take(15))
                {
                    var (_, monthUsed) = feedByLo.GetValueOrDefault(p.LoId);
                    var allocated = p.CacTuan.Sum(t => t.SoKg);
                    sb.AppendLine($"- Lô {p.LoNuoi?.MaLo}: Định mức {p.QuotaKg:N1} kg | Phân bổ tuần: {allocated:N1} kg | Thực tế đã cấp: {monthUsed:N1} kg");
                }
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.KeHoachCam,
                    Ngay = monthStart, Nguon = "Kế hoạch cám tháng",
                    PhamViKhiTraLoi = $"Tháng {today:MM/yyyy} · {feedPlans.Count} lô",
                    TrangThaiPhieuKhiTraLoi = "Đã cấu hình", TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
                });
            }
        }

        // Dữ liệu quản trị tài khoản (CHỈ CHỦ TRẠI, chỉ trường cho phép)
        if (includeAccounts && scope.Role == AiRole.ChuTrai &&
            (intent.Topics.HasFlag(AiTopic.Accounts) || intent.Topics.HasFlag(AiTopic.Assignment) || intent.Topics.HasFlag(AiTopic.Report)))
        {
            await AppendOwnerAccountSummaryAsync(sb, sources, assignments, today, ct);
        }

        if (scope.Role is AiRole.ChuTrai or AiRole.QuanLy && loIds.Count > 0)
        {
            await AppendFinanceContextAsync(sb, scope, loIds, ct);
        }

        // Đính kèm thêm nguồn phiếu chính thức tiêu biểu nếu còn chỗ
        if (sources.Count < 8 && loIds.Count > 0)
        {
            var ticketSources = await BuildOfficialTicketSourcesAsync(scope, includeWeighing: false, ct);
            foreach (var ts in ticketSources.Take(4))
            {
                ts.ThuTu = sources.Count;
                sources.Add(ts);
            }
        }

        return new AiContextBundle(sb.ToString(), sources);
    }

    // =========================================================================
    // CHẾ ĐỘ CŨ (TOAN_TRAI) — giữ nguyên để đọc và tiếp tục lịch sử cũ
    // =========================================================================
    private async Task<AiContextBundle> BuildLegacyFarmSummaryAsync(AiScope scope, CancellationToken ct)
    {
        var batches = await context.LoNuois.AsNoTracking()
            .Include(l => l.Chuongs)
            .Where(l => scope.LoIds.Contains(l.LoId) && l.DangHoatDong)
            .ToListAsync(ct);

        var loIds = batches.Select(b => b.LoId).ToList();
        var entries = loIds.Count == 0 ? [] : await context.SoPhatSinhs.AsNoTracking()
            .Include(s => s.PhieuCanCu)
            .Include(s => (s as ButToanGoc)!.ChiTiet)
            .Include(s => (s as ButToanDao)!.ButToanGoc).ThenInclude(d => d!.ChiTiet)
            .Where(s => s.PhieuCanCu != null && loIds.Contains(s.PhieuCanCu.LoId))
            .ToListAsync(ct);

        int tongMoDan = 0, tongChet = 0, tongXuat = 0, tongTon = 0;
        var entriesByLo = entries.GroupBy(s => s.PhieuCanCu!.LoId).ToDictionary(g => g.Key, g => g.ToList());

        var sb = new StringBuilder();
        sb.AppendLine($"[BÁO CÁO CÁC LÔ TRONG PHẠM VI ĐƯỢC PHÉP XEM] (Người hỏi: {AiScopeCatalog.RoleTitle(scope.Role)})");
        sb.AppendLine($"- Số lô đang nuôi trong phạm vi quản lý: {batches.Count} lô");

        var totalCamKg = loIds.Count == 0 ? 0m : await context.ChiTietGhiNhans.AsNoTracking()
            .Where(c => c.LoaiGhiNhan == LoaiGhiNhanConstants.Cam &&
                        c.PhieuNghiepVu != null &&
                        c.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                        loIds.Contains(c.PhieuNghiepVu.LoId))
            .SumAsync(c => (decimal?)c.SoKg, ct) ?? 0m;

        var alerts = new List<string>();
        foreach (var b in batches)
        {
            entriesByLo.TryGetValue(b.LoId, out var bEntries);
            var (bMo, bChet, bXuat, bTon, _) = AggregateStockEntries(bEntries ?? []);
            tongMoDan += bMo; tongChet += bChet; tongXuat += bXuat; tongTon += bTon;
            if (bMo > 0)
            {
                decimal haoHut = Math.Round((decimal)bChet / bMo * 100m, 1);
                if (haoHut > 3.0m) alerts.Add($"Lô {b.MaLo} có tỷ lệ chết cao {haoHut}% ({bChet}/{bMo} con)");
            }
        }

        double tyLeSong = tongMoDan > 0 ? Math.Round(100d * (tongTon + tongXuat) / tongMoDan, 1) : 0;
        sb.AppendLine($"- Tổng tồn đàn heo hiện tại: {tongTon:N0} con | Đã mở đàn: {tongMoDan:N0} con");
        sb.AppendLine($"- Tỉ lệ sống toàn trại: {tyLeSong:0.0}% (Heo chết: {tongChet:N0} con | Đã xuất bán: {tongXuat:N0} con)");
        sb.AppendLine($"- Tổng lượng cám tiêu thụ: {totalCamKg:N1} kg");
        if (alerts.Count > 0)
        {
            sb.AppendLine("- CÁC VẤN ĐỀ CẦN LƯU Ý:");
            foreach (var a in alerts) sb.AppendLine($"  * {a}");
        }

        if (scope.Role is AiRole.ChuTrai or AiRole.QuanLy && batches.Count > 0)
        {
            await AppendFinanceContextAsync(sb, scope, batches.Select(b => b.LoId).ToList(), ct);
        }

        var sources = await BuildOfficialTicketSourcesAsync(scope, includeWeighing: false, ct);
        if (sources.Count == 0)
            return new AiContextBundle(null, [], "Chưa có nguồn số liệu chính thức trong phạm vi đã chọn.");

        return new AiContextBundle(sb.ToString(), sources);
    }

    // =========================================================================
    // TRUY VẤN TÀI CHÍNH LÔ & TOÀN TRẠI (CHỈ DÀNH CHO CHỦ TRẠI & QUẢN LÝ)
    // =========================================================================
    private sealed record BatchFinanceSnap(
        long LoId, string MaLo, bool DangHoatDong,
        decimal DoanhThu, decimal TienGiong, decimal TienCam,
        decimal TienThuoc, decimal TienCong, decimal ChiKhac)
    {
        public decimal TongChiPhi => TienGiong + TienCam + TienThuoc + TienCong + ChiKhac;
        public decimal LoiNhuan => DoanhThu - TongChiPhi;
        public bool HasData => DoanhThu > 0 || TongChiPhi > 0;
    }

    private async Task<List<BatchFinanceSnap>> LoadFinanceSnapshotsAsync(IReadOnlyCollection<long> loIds, CancellationToken ct)
    {
        if (loIds.Count == 0) return [];
        var idList = loIds.Distinct().ToList();

        var lots = await context.LoNuois.AsNoTracking()
            .Where(l => idList.Contains(l.LoId))
            .OrderByDescending(l => l.DangHoatDong)
            .ThenByDescending(l => l.NgayTao)
            .Select(l => new { l.LoId, l.MaLo, l.DangHoatDong })
            .ToListAsync(ct);

        var hoSos = await context.HoSoTaiChinhLos.AsNoTracking()
            .Where(h => idList.Contains(h.LoId))
            .Select(h => new { h.LoId, h.TienBanHeo, h.TienGiong })
            .ToListAsync(ct);
        var hoSoMap = hoSos.ToDictionary(x => x.LoId);

        var exps = await context.KhoanChiPhiLos.AsNoTracking()
            .Where(k => idList.Contains(k.LoId))
            .GroupBy(k => new { k.LoId, k.LoaiChiPhi })
            .Select(g => new { g.Key.LoId, g.Key.LoaiChiPhi, Tong = g.Sum(x => x.ThanhTien) })
            .ToListAsync(ct);
        var expMap = exps.GroupBy(x => x.LoId).ToDictionary(g => g.Key, g => g.ToList());

        return lots.Select(l =>
        {
            hoSoMap.TryGetValue(l.LoId, out var hs);
            expMap.TryGetValue(l.LoId, out var list);
            return new BatchFinanceSnap(
                l.LoId,
                l.MaLo,
                l.DangHoatDong,
                hs?.TienBanHeo ?? 0m,
                hs?.TienGiong ?? 0m,
                list?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Cam).Sum(x => x.Tong) ?? 0m,
                list?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.ChuaBenh).Sum(x => x.Tong) ?? 0m,
                list?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.NhanCong).Sum(x => x.Tong) ?? 0m,
                list?.Where(x => x.LoaiChiPhi == LoaiChiPhiConstants.Khac).Sum(x => x.Tong) ?? 0m);
        }).ToList();
    }

    private async Task AppendFinanceContextAsync(StringBuilder sb, AiScope scope, IReadOnlyCollection<long> loIds, CancellationToken ct)
    {
        var snaps = await LoadFinanceSnapshotsAsync(loIds, ct);
        if (snaps.Count == 0) return;

        var tongDoanhThu = snaps.Sum(x => x.DoanhThu);
        var tongGiong = snaps.Sum(x => x.TienGiong);
        var tongCam = snaps.Sum(x => x.TienCam);
        var tongThuoc = snaps.Sum(x => x.TienThuoc);
        var tongCong = snaps.Sum(x => x.TienCong);
        var tongKhac = snaps.Sum(x => x.ChiKhac);
        var tongChi = snaps.Sum(x => x.TongChiPhi);
        var loiNhuan = tongDoanhThu - tongChi;
        var soLoCoDuLieu = snaps.Count(x => x.HasData);

        sb.AppendLine();
        sb.AppendLine($"[TÀI CHÍNH {(scope.Role == AiRole.ChuTrai ? "TOÀN TRẠI" : "CÁC LÔ PHỤ TRÁCH")} — TỪ MODULE /TaiChinhLo]");
        sb.AppendLine($"- Phạm vi: {snaps.Count} lô ({soLoCoDuLieu} lô đã có dữ liệu tài chính)");
        sb.AppendLine($"- Tổng doanh thu bán heo: {tongDoanhThu:N0} đ");
        sb.AppendLine($"- Tổng chi phí: {tongChi:N0} đ (Giống: {tongGiong:N0} đ | Cám: {tongCam:N0} đ | Thuốc: {tongThuoc:N0} đ | Công NV: {tongCong:N0} đ | Khác: {tongKhac:N0} đ)");
        sb.AppendLine($"- Lợi nhuận ròng: {(loiNhuan >= 0 ? "+" : "")}{loiNhuan:N0} đ" + (tongChi > 0 ? $" (Tỷ suất: {Math.Round(loiNhuan / tongChi * 100m, 1):0.0}%)" : ""));

        var withData = snaps.Where(x => x.HasData).Take(MaxLotsInTable).ToList();
        if (withData.Count > 0)
        {
            sb.AppendLine("- Chi tiết các lô có số liệu tài chính:");
            foreach (var s in withData)
            {
                sb.AppendLine($"  * Lô {s.MaLo} ({(s.DangHoatDong ? "Đang nuôi" : "Đã kết thúc")}): Doanh thu {s.DoanhThu:N0} đ | Chi phí {s.TongChiPhi:N0} đ (Giống {s.TienGiong:N0}, Cám {s.TienCam:N0}) | Lời/Lỗ {(s.LoiNhuan >= 0 ? "+" : "")}{s.LoiNhuan:N0} đ");
            }
        }
    }

    private async Task<AiContextBundle> BuildDirectFinanceAnswerAsync(AiScope scope, IReadOnlyCollection<long> loIds, CancellationToken ct)
    {
        var snaps = await LoadFinanceSnapshotsAsync(loIds, ct);
        var scopeTitle = scope.Mode == PhamViAIConstants.MotLo && snaps.Count == 1
            ? $"Lô {snaps[0].MaLo}"
            : (scope.Role == AiRole.ChuTrai ? "toàn trại" : "các lô bạn phụ trách");

        if (snaps.Count == 0)
        {
            return new AiContextBundle(null, [], $"Hiện chưa có lô nuôi nào trong phạm vi **{scopeTitle}** để tổng hợp tài chính.");
        }

        var tongDoanhThu = snaps.Sum(x => x.DoanhThu);
        var tongGiong = snaps.Sum(x => x.TienGiong);
        var tongCam = snaps.Sum(x => x.TienCam);
        var tongThuoc = snaps.Sum(x => x.TienThuoc);
        var tongCong = snaps.Sum(x => x.TienCong);
        var tongKhac = snaps.Sum(x => x.ChiKhac);
        var tongChi = snaps.Sum(x => x.TongChiPhi);
        var loiNhuan = tongDoanhThu - tongChi;
        var soLoCoDuLieu = snaps.Count(x => x.HasData);
        var soLoLoi = snaps.Count(x => x.HasData && x.LoiNhuan >= 0);
        var soLoLo = snaps.Count(x => x.HasData && x.LoiNhuan < 0);

        var md = new StringBuilder();
        md.AppendLine($"**Tổng hợp tài chính {scopeTitle}** *(tính đến {scope.ResolvedAt:dd/MM/yyyy HH:mm}, gồm {soLoCoDuLieu}/{snaps.Count} lô đã ghi nhận số liệu tài chính)*:");
        md.AppendLine();
        md.AppendLine($"- **Tổng doanh thu bán heo:** **{tongDoanhThu:N0} đ**");
        md.AppendLine($"- **Tổng chi phí:** **{tongChi:N0} đ** *(Cám: {tongCam:N0} đ · Giống: {tongGiong:N0} đ · Thuốc: {tongThuoc:N0} đ · Công NV: {tongCong:N0} đ · Khác: {tongKhac:N0} đ)*");
        md.AppendLine($"- **Lợi nhuận ròng:** **{(loiNhuan >= 0 ? "+" : "")}{loiNhuan:N0} đ**" + (tongChi > 0 ? $" *(Tỷ suất: {Math.Round(loiNhuan / tongChi * 100m, 1):0.0}%)*" : ""));
        if (snaps.Count > 1)
        {
            md.AppendLine($"- **Phân bổ theo lô:** {soLoLoi} lô đang lời · {soLoLo} lô đang lỗ · {snaps.Count - soLoCoDuLieu} lô chưa nhập tài chính.");
        }

        var withData = snaps.Where(x => x.HasData).Take(15).ToList();
        if (withData.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("| Lô nuôi | Trạng thái | Doanh thu | Tổng chi phí | Lời / Lỗ |");
            md.AppendLine("|---|---|---:|---:|---:|");
            foreach (var s in withData)
            {
                md.AppendLine($"| {s.MaLo} | {(s.DangHoatDong ? "Đang nuôi" : "Đã kết thúc")} | {s.DoanhThu:N0} đ | {s.TongChiPhi:N0} đ | {(s.LoiNhuan >= 0 ? "+" : "")}{s.LoiNhuan:N0} đ |");
            }
        }
        else
        {
            md.AppendLine();
            md.AppendLine("Hiện chưa có lô nào được nhập doanh thu hoặc chi phí. Bạn có thể vào mục **Tính Lời / Lỗ Lô Heo** (`/TaiChinhLo`) để cập nhật số liệu.");
        }

        return new AiContextBundle(null, [], md.ToString().TrimEnd());
    }

    // =========================================================================
    // TRUY VẤN PHỤ TRỢ (CHỈ ĐỌC, LỌC TRƯỜNG THEO VAI TRÒ)
    // =========================================================================
    private sealed record AssignmentRow(
        long PhanCongId, long LoId, string MaLo, string NguoiDungId, string HoTen,
        string RoleCode, string RoleName, DateTime TuLuc, DateTime? DenLuc, bool IsActive);

    private async Task<List<AssignmentRow>> LoadAssignmentsAsync(
        IReadOnlyCollection<long> loIds, DateTime now, string? onlyUserId, CancellationToken ct)
    {
        var query = context.PhanCongs.AsNoTracking()
            .Include(p => p.LoNuoi)
            .Include(p => p.NguoiDung)
            .Where(p => loIds.Contains(p.LoId) && p.TuLuc <= now);
        if (!string.IsNullOrEmpty(onlyUserId))
            query = query.Where(p => p.NguoiDungId == onlyUserId);

        var rows = await query.OrderByDescending(p => p.TuLuc).Take(120).ToListAsync(ct);
        var userIds = rows.Select(r => r.NguoiDungId).Distinct().ToList();
        var userRoles = userIds.Count == 0 ? new Dictionary<string, string>() :
            (await (from ur in context.UserRoles.AsNoTracking()
                    join r in context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                    where userIds.Contains(ur.UserId)
                    select new { ur.UserId, RoleName = r.Name ?? "" }).ToListAsync(ct))
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName).FirstOrDefault() ?? "");

        return rows.Select(r =>
        {
            var code = userRoles.GetValueOrDefault(r.NguoiDungId, "");
            var active = r.TuLuc <= now && (r.DenLuc == null || r.DenLuc > now);
            return new AssignmentRow(r.PhanCongId, r.LoId, r.LoNuoi?.MaLo ?? "", r.NguoiDungId,
                DisplayName(r.NguoiDung), code, RoleDisplayName(code), r.TuLuc, r.DenLuc, active);
        }).ToList();
    }

    private async Task AppendOwnerAccountSummaryAsync(
        StringBuilder sb, List<NguonHoiDapAI> sources, List<AssignmentRow> assignments, DateTime today, CancellationToken ct)
    {
        // Chỉ chọn Id, HoTen, DangHoatDong và vai trò. KHÔNG chọn mật khẩu, email, SĐT, token, stamp.
        var users = await context.Users.AsNoTracking()
            .Select(u => new { u.Id, u.HoTen, u.DangHoatDong })
            .ToListAsync(ct);
        var roles = await (from ur in context.UserRoles.AsNoTracking()
                           join r in context.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           select new { ur.UserId, Role = r.Name ?? "" }).ToListAsync(ct);
        var roleByUser = roles.GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Role).OrderBy(r => r).ToList());

        var activeLotsByUser = assignments.Where(a => a.IsActive)
            .GroupBy(a => a.NguoiDungId)
            .ToDictionary(g => g.Key, g => g.Select(a => a.MaLo).Distinct().OrderBy(m => m).ToList());

        var roleCounts = AppRoles.AllRoles.Select(r =>
            $"{RoleDisplayName(r)}: {users.Count(u => roleByUser.TryGetValue(u.Id, out var rl) && rl.Contains(r))}");
        int unassignedRole = users.Count(u => !roleByUser.ContainsKey(u.Id) || roleByUser[u.Id].Count == 0);

        sb.AppendLine($"\nTHỐNG KÊ TÀI KHOẢN & VAI TRÒ (trường được phép: Tên hiển thị, Vai trò, Trạng thái, Lô phụ trách):");
        sb.AppendLine($"- Tổng tài khoản: {users.Count} (Đang hoạt động: {users.Count(u => u.DangHoatDong)} | Đã khóa: {users.Count(u => !u.DangHoatDong)})");
        sb.AppendLine($"- Phân bố vai trò: {string.Join(", ", roleCounts)}, Chưa gán vai trò: {unassignedRole}");

        sb.AppendLine("| Tên hiển thị | Vai trò | Trạng thái | Lô đang phụ trách |");
        sb.AppendLine("|---|---|---|---|");
        sb.AppendLine($"Hiển thị {Math.Min(users.Count, MaxAccountRows)}/{users.Count} tài khoản.");
        foreach (var u in users.OrderBy(u => u.HoTen).ThenBy(u => u.Id).Take(MaxAccountRows))
        {
            var rList = roleByUser.TryGetValue(u.Id, out var rl) && rl.Count > 0
                ? string.Join(", ", rl.Select(RoleDisplayName)) : "Chưa gán vai trò";
            var lots = activeLotsByUser.TryGetValue(u.Id, out var ls) && ls.Count > 0
                ? string.Join(", ", ls) : "Không";
            var name = string.IsNullOrWhiteSpace(u.HoTen) ? "(Chưa đặt tên)" : u.HoTen;
            sb.AppendLine($"| {name} | {rList} | {(u.DangHoatDong ? "Đang hoạt động" : "Đã khóa")} | {lots} |");
        }

        // Thống kê vận hành 7 ngày gần nhất (chỉ số đếm tổng hợp)
        var sinceUtc = DateTime.UtcNow.AddDays(-7);
        var loginOk = await context.LoginAuditEvents.AsNoTracking().CountAsync(e => e.OccurredUtc >= sinceUtc && e.Result == "Success", ct);
        var aiCalls = await context.AiUsageEvents.AsNoTracking().CountAsync(e => e.OccurredUtc >= sinceUtc, ct);
        sb.AppendLine($"- Thống kê 7 ngày gần nhất: {loginOk} lượt đăng nhập thành công, {aiCalls} lượt gọi AI.");

        sources.Add(new NguonHoiDapAI
        {
            ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.TaiKhoan,
            Ngay = today, Nguon = "Thống kê tài khoản & vai trò",
            PhamViKhiTraLoi = $"{users.Count} tài khoản · chỉ gồm tên hiển thị, vai trò, trạng thái",
            TrangThaiPhieuKhiTraLoi = "Chỉ đọc (giám sát)", TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
        });
    }

    private async Task<List<NguonHoiDapAI>> BuildOfficialTicketSourcesAsync(AiScope scope, bool includeWeighing, CancellationToken ct)
    {
        List<NguonHoiDapAI> sources = [];
        if (scope.LoIds.Count == 0) return sources;
        var canReadRestrictedTickets = scope.Role is AiRole.ChuTrai or AiRole.QuanLy;
        var details = context.ChiTietGhiNhans.AsNoTracking()
            .Where(d => d.PhieuNghiepVu != null && scope.LoIds.Contains(d.PhieuNghiepVu.LoId) &&
                        d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc);

        foreach (var (kind, label, fromLedger) in new[]
        {
            (LoaiGhiNhanConstants.MoDan, "Mở đàn", true),
            (LoaiGhiNhanConstants.Chet, "Hao hụt", true),
            (LoaiGhiNhanConstants.XuatDan, "Xuất đàn", true),
            (LoaiGhiNhanConstants.Cam, "Cấp cám", false),
            (LoaiGhiNhanConstants.CanMau, "Cân mẫu", false)
        })
        {
            if (!includeWeighing && kind == LoaiGhiNhanConstants.CanMau) continue;
            var matching = details.Where(d => d.LoaiGhiNhan == kind);
            if (fromLedger)
                matching = matching.Where(d => d.SoPhatSinh != null && !context.SoPhatSinhs.OfType<ButToanDao>()
                    .Any(s => s.ButToanGocId == d.SoPhatSinh.ButToanId));
            var selected = await matching.OrderByDescending(d => d.PhatSinhLuc).ThenByDescending(d => d.ChiTietId)
                .Take(2).Select(d => new
                {
                    d.PhieuId, d.PhatSinhLuc, d.PhieuNghiepVu!.LoId, d.PhieuNghiepVu.LoNuoi!.MaLo,
                    d.PhieuNghiepVu.MaPhieu, d.PhieuNghiepVu.LoaiPhieu,
                    Closed = context.NhatKyNgays.Where(n => n.LoId == d.PhieuNghiepVu.LoId && n.Ngay == d.PhatSinhLuc.Date)
                        .Select(n => (bool?)n.ChotLuc.HasValue).FirstOrDefault()
                }).ToListAsync(ct);
            foreach (var row in selected)
            {
                var canReadTicket = canReadRestrictedTickets || row.LoaiPhieu is LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.CanMau;
                sources.Add(new NguonHoiDapAI
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.Phieu,
                    LoId = row.LoId, MaLoKhiTraLoi = row.MaLo, Ngay = row.PhatSinhLuc.Date,
                    Nguon = label, PhieuId = canReadTicket ? row.PhieuId : null,
                    MaPhieuKhiTraLoi = canReadTicket ? row.MaPhieu : null,
                    TrangThaiPhieuKhiTraLoi = "Chính thức",
                    TrangThaiNhatKyKhiTraLoi = row.Closed == true ? "Đã chốt" : row.Closed == false ? "Chưa chốt" : "Chưa có nhật ký"
                });
            }
        }
        return sources;
    }

    private static void AppendLotAssignments(StringBuilder sb, string maLo, List<AssignmentRow> assignments, DateTime now, bool selfOnly)
    {
        var active = assignments.Where(a => a.IsActive).ToList();
        sb.AppendLine($"- Phân công {(selfOnly ? "của bạn" : "hiện tại")} tại lô {maLo}: " +
                      (active.Count == 0 ? "Chưa có phân công hiệu lực." :
                          string.Join("; ", active.Select(a => $"{a.HoTen} ({a.RoleName}, từ {a.TuLuc:dd/MM/yyyy})"))));
        if (!selfOnly)
        {
            var past = assignments.Where(a => !a.IsActive).Take(5).ToList();
            if (past.Count > 0)
                sb.AppendLine("- Lịch sử bàn giao gần nhất: " +
                              string.Join("; ", past.Select(a => $"{a.HoTen} ({a.RoleName}, {a.TuLuc:dd/MM/yyyy} - {a.DenLuc:dd/MM/yyyy})")));
        }
    }

    private static void AppendJournalSummary(StringBuilder sb, DateTime today, NhatKyNgay? todayJournal, int openRecentCount)
    {
        if (todayJournal == null)
            sb.AppendLine($"- Nhật ký ngày hôm nay ({today:dd/MM/yyyy}): Chưa ghi nhận (0/3 cờ kiểm tra). Số ngày chưa chốt trong 7 ngày qua: {openRecentCount}.");
        else
        {
            var flags = new[]
            {
                $"Cám: {(todayJournal.DaKiemTraCam ? "Đã kiểm tra" : "Chưa")}",
                $"Chết: {(todayJournal.DaKiemTraChet ? "Đã kiểm tra" : "Chưa")}",
                $"Quan sát: {(todayJournal.DaKiemTraQuanSat ? "Đã kiểm tra" : "Chưa")}"
            };
            sb.AppendLine($"- Nhật ký ngày hôm nay ({today:dd/MM/yyyy}): {(todayJournal.ChotLuc.HasValue ? $"Đã chốt lúc {todayJournal.ChotLuc:HH:mm}" : "Chưa chốt")} ({string.Join(", ", flags)}). Số ngày chưa chốt trong 7 ngày qua: {openRecentCount}.");
        }
    }

    private static (int MoDan, int Chet, int Xuat, int Ton, decimal KgXuat) AggregateStockEntries(IEnumerable<SoPhatSinh> entries)
    {
        int moDan = 0, chet = 0, xuat = 0, ton = 0;
        decimal kgXuat = 0m;
        foreach (var s in entries)
        {
            if (s.ChiTietNguon != null)
            {
                int c = s.ChiTietNguon.SoCon ?? 0;
                decimal kg = s.ChiTietNguon.SoKg ?? 0m;
                if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan) { moDan += c; ton += c; }
                else if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet) { chet += c; ton -= c; }
                else if (s.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan) { xuat += c; ton -= c; kgXuat += kg; }
            }
            else if (s.DaoButToan?.ChiTietNguon != null)
            {
                int c = s.DaoButToan.ChiTietNguon.SoCon ?? 0;
                decimal kg = s.DaoButToan.ChiTietNguon.SoKg ?? 0m;
                if (s.DaoButToan.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan) { moDan -= c; ton -= c; }
                else if (s.DaoButToan.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.Chet) { chet -= c; ton += c; }
                else if (s.DaoButToan.ChiTietNguon.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan) { xuat -= c; ton += c; kgXuat -= kg; }
            }
        }
        return (moDan, chet, xuat, ton, kgXuat);
    }

    private static string DisplayName(Models.ApplicationUser? user) =>
        string.IsNullOrWhiteSpace(user?.HoTen) ? "(Chưa rõ)" : user.HoTen;

    private static string RoleDisplayName(string role) => role switch
    {
        AppRoles.Admin => "Quản trị viên",
        AppRoles.ChuTrai => "Chủ trại",
        AppRoles.QuanLy => "Quản lý",
        AppRoles.NhanVien => "Nhân viên",
        _ => "Chưa gán vai trò"
    };

    private static string TicketStatusLabel(string status) => status switch
    {
        TrangThaiPhieuConstants.Nhap => "Nháp",
        TrangThaiPhieuConstants.ChoXacNhan => "Chờ xác nhận",
        TrangThaiPhieuConstants.ChinhThuc => "Chính thức",
        TrangThaiPhieuConstants.TraLai => "Trả lại",
        TrangThaiPhieuConstants.Huy => "Đã hủy",
        _ => status
    };

    private static string TicketTypeLabel(string type) => type switch
    {
        LoaiPhieuConstants.MoLo => "Mở lô",
        LoaiPhieuConstants.ChamSoc => "Chăm sóc",
        LoaiPhieuConstants.CanMau => "Cân mẫu",
        LoaiPhieuConstants.KiemDem => "Kiểm đếm",
        LoaiPhieuConstants.XuatBan => "Xuất bán",
        LoaiPhieuConstants.DieuChinh => "Điều chỉnh",
        LoaiPhieuConstants.KetThucLo => "Kết thúc lô",
        LoaiPhieuConstants.MoLaiLo => "Mở lại lô",
        _ => type
    };
}
