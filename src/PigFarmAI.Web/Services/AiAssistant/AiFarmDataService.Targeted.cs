using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services.AiAssistant;

public sealed partial class AiFarmDataService
{
    private static readonly Regex TargetNamePattern = new(
        """\b(?:nguoi dung|nhan vien|quan ly|tai khoan|nguoi lap|nguoi phu trach)\s+["“]([^"”]+)["”]""",
        RegexOptions.Compiled);
    private static readonly Regex TargetCodePattern = new(
        """\b(phieu|lo)\s+(?:ma\s+)?(?:["“]([^"”]+)["”]|([\p{L}\d_-]*[\d_-][\p{L}\d_-]*))(?=$|[\s?!,.;])""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TargetDatePattern = new(
        @"(?<![\w-])(\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}/\d{4})(?![\w-])",
        RegexOptions.Compiled);

    private sealed record CandidateUser(string Id, string HoTen, bool DangHoatDong, string NormalizedName);

    private async Task<AiContextBundle?> TryBuildTargetedContextAsync(
        AiScope scope, string question, AiQuestionIntent intent, CancellationToken ct)
    {
        var normalizedQuestion = AiQuestionAnalyzer.Normalize(question);
        var quotedName = TargetNamePattern.Match(normalizedQuestion).Groups[1].Value;

        string? ticketCode = null;
        string? lotCode = null;
        var normalizedLabels = Regex.Replace(question, @"\b(?:phiếu|lô|mã)\b",
            m => AiQuestionAnalyzer.Normalize(m.Value), RegexOptions.IgnoreCase);
        foreach (Match match in TargetCodePattern.Matches(normalizedLabels))
        {
            var code = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value;
            if (match.Groups[1].Value.Equals("phieu", StringComparison.OrdinalIgnoreCase))
                ticketCode ??= code;
            else
                lotCode ??= code;
        }

        var dateMatches = TargetDatePattern.Matches(question);
        var dates = new List<DateTime>();
        foreach (Match match in dateMatches)
        {
            if (!DateTime.TryParseExact(match.Value, ["yyyy-MM-dd", "d/M/yyyy"], CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date) || date == DateTime.MaxValue.Date)
                return new(null, [], "Ngày tra cứu không hợp lệ. Hãy dùng định dạng ngày/tháng/năm.");
            dates.Add(date);
        }
        if (dates.Count > 2 || (dates.Count == 2 && dates[0] > dates[1]))
            return new(null, [], "Hãy nhập một ngày hoặc một khoảng ngày theo thứ tự từ ngày đến ngày.");

        // Hỗ trợ mốc thời gian tự nhiên (hôm qua, tuần trước, 7 ngày qua, tháng trước...) khi chưa ghi ngày cụ thể.
        if (dates.Count == 0 && TryResolveRelativeDateRange(normalizedQuestion, scope.ResolvedAt.Date, out var relStart, out var relEnd))
        {
            dates.Add(relStart);
            if (relEnd != relStart) dates.Add(relEnd);
        }

        // Đọc danh sách lô được phép và khớp trực tiếp mã lô thực tế (hỗ trợ cả mã có khoảng trắng như "LO 05").
        var permittedLotList = await context.LoNuois.AsNoTracking()
            .Where(l => scope.LoIds.Contains(l.LoId))
            .Select(l => new { l.LoId, l.MaLo })
            .ToListAsync(ct);

        var mentionedLotIds = AiQuestionAnalyzer.FindMentionedLots(
            question, permittedLotList.Select(l => (l.LoId, l.MaLo)));

        List<long> lotIds;
        bool hasExplicitLotFilter = false;
        if (mentionedLotIds.Count > 0)
        {
            lotIds = mentionedLotIds;
            hasExplicitLotFilter = true;
            lotCode = null; // Đã khớp chính xác mã lô thực tế (kể cả mã có dấu cách như "LO 05")
        }
        else if (lotCode != null)
        {
            // Ở chế độ MOT_LO, lô đã được chọn rõ từ dropdown/liên kết; tránh hiểu nhầm số trong câu thành mã lô khác.
            if (scope.Mode == PhamViAIConstants.MotLo)
            {
                lotIds = permittedLotList.Select(l => l.LoId).ToList();
                lotCode = null;
            }
            else
            {
                lotIds = permittedLotList
                    .Where(l => string.Equals(l.MaLo, lotCode, StringComparison.OrdinalIgnoreCase))
                    .Select(l => l.LoId)
                    .ToList();
                hasExplicitLotFilter = true;
            }
        }
        else
        {
            lotIds = permittedLotList.Select(l => l.LoId).ToList();
        }

        List<CandidateUser>? matchedPeople = null;
        var hasPersonTarget = quotedName.Length > 0;
        if (!hasPersonTarget)
        {
            matchedPeople = await FindUnquotedPeopleInScopeAsync(scope, lotIds, normalizedQuestion, ct);
            if (matchedPeople.Count > 0) hasPersonTarget = true;
        }

        if (!hasPersonTarget && ticketCode == null && !hasExplicitLotFilter && dates.Count == 0)
            return null;

        if (hasExplicitLotFilter && lotIds.Count == 0)
            return new(null, [], "Không tìm thấy lô trong phạm vi bạn được phép tra cứu.");

        if (hasExplicitLotFilter && lotIds.Count == 1 && !hasPersonTarget && ticketCode == null && dates.Count == 0
            && scope.Mode != PhamViAIConstants.ViecCuaToi)
            return await BuildSingleLotAsync(scope with { LoId = lotIds[0], LoIds = lotIds }, intent, ct);

        var from = dates.Count == 0 ? (DateTime?)null : dates[0];
        var to = dates.Count == 0 ? (DateTime?)null : dates[^1].AddDays(1);
        var sb = new StringBuilder("KẾT QUẢ TRA CỨU ĐÍCH DANH THEO ĐIỀU KIỆN\n");
        if (from.HasValue && to.HasValue)
            sb.AppendLine($"- Kỳ tra cứu: {from:dd/MM/yyyy}–{to.Value.AddDays(-1):dd/MM/yyyy}.");

        var sources = new List<NguonHoiDapAI>();
        string? personId = null;

        if (hasPersonTarget)
        {
            var people = matchedPeople ?? await FindQuotedPeopleInScopeAsync(scope, lotIds, quotedName, ct);
            if (people.Count != 1)
                return new(null, [], people.Count == 0
                    ? "Không tìm thấy người phù hợp trong phạm vi tra cứu."
                    : "Có nhiều người cùng tên trong phạm vi tra cứu. Hãy bổ sung họ tên đầy đủ hoặc mã lô để xác định người cần hỏi.");

            var person = people[0];
            personId = person.Id;
            var roles = await (from ur in context.UserRoles.AsNoTracking()
                               join role in context.Roles.AsNoTracking() on ur.RoleId equals role.Id
                               where ur.UserId == person.Id
                               select role.Name).ToListAsync(ct);
            var personLabel = $"{person.HoTen} | {string.Join(", ", roles.Select(r => RoleDisplayName(r ?? "")))}";
            if (scope.Role == AiRole.ChuTrai && scope.Mode == PhamViAIConstants.HeThong)
                personLabel += person.DangHoatDong ? " | Đang hoạt động" : " | Đã khóa";
            sb.AppendLine($"- Nhân sự: {personLabel}");

            var assignments = context.PhanCongs.AsNoTracking()
                .Where(a => a.NguoiDungId == personId && lotIds.Contains(a.LoId));
            if (from.HasValue)
                assignments = assignments.Where(a => a.TuLuc < to && (a.DenLuc == null || a.DenLuc > from));
            else
                assignments = assignments.Where(a => a.TuLuc <= scope.ResolvedAt &&
                    (a.DenLuc == null || a.DenLuc > scope.ResolvedAt));

            var total = await assignments.CountAsync(ct);
            var items = await assignments.OrderByDescending(a => a.TuLuc).ThenByDescending(a => a.PhanCongId)
                .Take(15).Select(a => new { a.PhanCongId, a.LoId, a.LoNuoi!.MaLo, a.TuLuc, a.DenLuc }).ToListAsync(ct);
            sb.AppendLine($"- Hiển thị {items.Count}/{total} phân công trong phạm vi.");
            foreach (var a in items)
            {
                var denText = a.DenLuc.HasValue ? a.DenLuc.Value.ToString("dd/MM/yyyy HH:mm") : "Đang hiệu lực";
                sb.AppendLine($"  * Lô {a.MaLo} | Từ {a.TuLuc:dd/MM/yyyy HH:mm} | Đến: {denText}");
                sources.Add(new()
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.PhanCong,
                    LoId = a.LoId, MaLoKhiTraLoi = a.MaLo, Ngay = a.TuLuc.Date, Nguon = "Phân công",
                    MaThamChieu = $"PC-{a.PhanCongId}", TrangThaiPhieuKhiTraLoi = a.DenLuc.HasValue ? "Đã kết thúc" : "Đang hiệu lực",
                    TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
                });
            }
            if (scope.Role == AiRole.ChuTrai && scope.Mode == PhamViAIConstants.HeThong && sources.Count == 0)
            {
                sources.Add(new()
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.TaiKhoan,
                    Ngay = scope.ResolvedAt.Date, Nguon = "Tài khoản và vai trò",
                    PhamViKhiTraLoi = person.HoTen,
                    TrangThaiPhieuKhiTraLoi = "Chỉ đọc (giám sát)", TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
                });
            }
        }

        if (ticketCode != null || intent.Topics.HasFlag(AiTopic.Tickets))
        {
            var tickets = context.PhieuNghiepVus.AsNoTracking().Where(p => lotIds.Contains(p.LoId));
            if (scope.Role == AiRole.NhanVien)
                tickets = tickets.Where(p => p.NguoiLapId == scope.UserId &&
                    (p.LoaiPhieu == LoaiPhieuConstants.ChamSoc || p.LoaiPhieu == LoaiPhieuConstants.CanMau ||
                     p.LoaiPhieu == LoaiPhieuConstants.KiemDem));
            else
                tickets = tickets.Where(p => p.TrangThai != TrangThaiPhieuConstants.Nhap || p.NguoiLapId == scope.UserId);
            if (personId != null)
                tickets = tickets.Where(p => p.NguoiLapId == personId);
            if (ticketCode != null)
                tickets = tickets.Where(p => p.MaPhieu == ticketCode);
            if (from.HasValue)
                tickets = tickets.Where(p => p.TaoLuc >= from && p.TaoLuc < to);
            if (ticketCode == null && (normalizedQuestion.Contains("cho duyet") || normalizedQuestion.Contains("cho xac nhan")))
                tickets = tickets.Where(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);

            var total = await tickets.CountAsync(ct);
            var items = await tickets.OrderByDescending(p => p.TaoLuc).ThenByDescending(p => p.PhieuId)
                .Take(MaxPendingTickets).Include(p => p.LoNuoi).Include(p => p.NguoiLap).ToListAsync(ct);
            sb.AppendLine($"- Hiển thị {items.Count}/{total} phiếu phù hợp (lọc theo ngày lập).");
            foreach (var p in items)
            {
                var status = TicketStatusLabel(p.TrangThai);
                sb.AppendLine($"  * {p.MaPhieu} | Lô {p.LoNuoi?.MaLo} | {TicketTypeLabel(p.LoaiPhieu)} | {status} | {DisplayName(p.NguoiLap)} | {p.TaoLuc:dd/MM/yyyy HH:mm}");
                sources.Add(new()
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.Phieu,
                    LoId = p.LoId, MaLoKhiTraLoi = p.LoNuoi?.MaLo,
                    PhieuId = p.PhieuId, MaPhieuKhiTraLoi = p.MaPhieu, Ngay = p.TaoLuc.Date,
                    Nguon = TicketTypeLabel(p.LoaiPhieu), TrangThaiPhieuKhiTraLoi = status,
                    TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
                });
            }
        }

        if (from.HasValue && ticketCode == null && personId == null && intent.Topics.HasFlag(AiTopic.Journal))
        {
            var journals = context.NhatKyNgays.AsNoTracking()
                .Where(n => lotIds.Contains(n.LoId) && n.Ngay >= from && n.Ngay < to);
            var total = await journals.CountAsync(ct);
            var items = await journals.OrderByDescending(n => n.Ngay).ThenByDescending(n => n.NhatKyId).Take(15)
                .Select(n => new { n.NhatKyId, n.LoId, n.LoNuoi!.MaLo, n.Ngay, n.ChotLuc }).ToListAsync(ct);
            sb.AppendLine($"- Hiển thị {items.Count}/{total} ngày nhật ký đã ghi nhận trong kỳ.");
            foreach (var n in items)
            {
                var status = n.ChotLuc.HasValue ? "Đã chốt" : "Chưa chốt";
                sb.AppendLine($"  * Lô {n.MaLo} | {n.Ngay:dd/MM/yyyy} | {status}");
                sources.Add(new()
                {
                    ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.NhatKy,
                    LoId = n.LoId, MaLoKhiTraLoi = n.MaLo, Ngay = n.Ngay, Nguon = "Nhật ký ngày",
                    MaThamChieu = $"NK-{n.NhatKyId}", TrangThaiPhieuKhiTraLoi = status,
                    TrangThaiNhatKyKhiTraLoi = status
                });
            }
        }

        // Tổng hợp số liệu chăn nuôi (cám, hao hụt, xuất đàn, mở đàn, cân mẫu) theo khoảng ngày.
        var wantsPeriodMetrics = from.HasValue && ticketCode == null &&
            (intent.Topics.HasFlag(AiTopic.Feed) || intent.Topics.HasFlag(AiTopic.Herd) ||
             intent.Topics.HasFlag(AiTopic.Report) || sources.Count == 0);
        if (wantsPeriodMetrics && lotIds.Count > 0)
        {
            var metricLotIds = lotIds;
            if (personId != null)
            {
                var assignedLots = await context.PhanCongs.AsNoTracking()
                    .Where(a => a.NguoiDungId == personId && lotIds.Contains(a.LoId) &&
                                a.TuLuc < to && (a.DenLuc == null || a.DenLuc > from))
                    .Select(a => a.LoId).Distinct().ToListAsync(ct);
                metricLotIds = assignedLots;
            }
            if (metricLotIds.Count > 0)
            {
                await AppendPeriodLivestockMetricsAsync(scope, sb, sources, metricLotIds, from!.Value, to!.Value, ct);
            }
        }

        return sources.Count > 0
            ? new(sb.ToString(), sources)
            : new(null, [], sb.ToString() + "\nKhông có dữ liệu phù hợp trong phạm vi và khoảng thời gian đã chọn.");
    }

    private async Task AppendPeriodLivestockMetricsAsync(
        AiScope scope, StringBuilder sb, List<NguonHoiDapAI> sources,
        List<long> lotIds, DateTime from, DateTime to, CancellationToken ct)
    {
        var details = await context.ChiTietGhiNhans.AsNoTracking()
            .Where(d => d.PhieuNghiepVu != null &&
                        lotIds.Contains(d.PhieuNghiepVu.LoId) &&
                        d.PhieuNghiepVu.TrangThai == TrangThaiPhieuConstants.ChinhThuc &&
                        d.PhatSinhLuc >= from && d.PhatSinhLuc < to &&
                        (d.LoaiGhiNhan == LoaiGhiNhanConstants.Cam ||
                         d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet ||
                         d.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan ||
                         d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan ||
                         d.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau))
            .Where(d => (d.LoaiGhiNhan != LoaiGhiNhanConstants.MoDan &&
                         d.LoaiGhiNhan != LoaiGhiNhanConstants.Chet &&
                         d.LoaiGhiNhan != LoaiGhiNhanConstants.XuatDan) ||
                        (d.SoPhatSinh != null && !context.SoPhatSinhs.OfType<ButToanDao>()
                            .Any(rev => rev.ButToanGocId == d.SoPhatSinh.ButToanId)))
            .Select(d => new
            {
                d.ChiTietId,
                d.PhieuId,
                d.LoaiGhiNhan,
                d.PhatSinhLuc,
                d.SoCon,
                d.SoKg,
                d.PhieuNghiepVu!.LoId,
                MaLo = d.PhieuNghiepVu.LoNuoi!.MaLo,
                d.PhieuNghiepVu.MaPhieu,
                d.PhieuNghiepVu.LoaiPhieu
            })
            .ToListAsync(ct);

        if (details.Count == 0)
        {
            sb.AppendLine($"- Phát sinh chăn nuôi kỳ {from:dd/MM/yyyy}–{to.AddDays(-1):dd/MM/yyyy}: 0 bản ghi chính thức (chưa ghi nhận phát sinh).");
            return;
        }

        var totalCam = details.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(d => d.SoKg ?? 0m);
        var totalChet = details.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(d => d.SoCon ?? 0);
        var totalXuatCon = details.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(d => d.SoCon ?? 0);
        var totalXuatKg = details.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(d => d.SoKg ?? 0m);
        var totalMoCon = details.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(d => d.SoCon ?? 0);
        var canMauCount = details.Count(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.CanMau);

        sb.AppendLine($"\nTỔNG HỢP PHÁT SINH CHĂN NUÔI KỲ {from:dd/MM/yyyy}–{to.AddDays(-1):dd/MM/yyyy} ({details.Count} dòng chính thức):");
        sb.AppendLine($"- Cấp cám: {totalCam:N1} kg | Heo chết: {totalChet:N0} con | Xuất bán: {totalXuatCon:N0} con ({totalXuatKg:N1} kg) | Mở đàn: {totalMoCon:N0} con | Cân mẫu: {canMauCount} đợt");

        var byLot = details.GroupBy(d => new { d.LoId, d.MaLo }).OrderBy(g => g.Key.MaLo).ToList();
        sb.AppendLine($"- Chi tiết theo lô (hiển thị {Math.Min(15, byLot.Count)}/{byLot.Count} lô có phát sinh):");
        sb.AppendLine("| Mã lô | Cám (kg) | Heo chết (con) | Xuất bán (con) | Mở đàn (con) |");
        sb.AppendLine("|---|---:|---:|---:|---:|");
        foreach (var g in byLot.Take(15))
        {
            var cam = g.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Cam).Sum(d => d.SoKg ?? 0m);
            var chet = g.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.Chet).Sum(d => d.SoCon ?? 0);
            var xuat = g.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.XuatDan).Sum(d => d.SoCon ?? 0);
            var mo = g.Where(d => d.LoaiGhiNhan == LoaiGhiNhanConstants.MoDan).Sum(d => d.SoCon ?? 0);
            sb.AppendLine($"| {g.Key.MaLo} | {cam:N1} | {chet:N0} | {xuat:N0} | {mo:N0} |");
        }

        sources.Add(new()
        {
            ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.TongHop,
            Ngay = to.AddDays(-1), Nguon = "Tổng hợp phát sinh theo kỳ",
            PhamViKhiTraLoi = $"{from:dd/MM/yyyy}–{to.AddDays(-1):dd/MM/yyyy} · {byLot.Count} lô ({details.Count} dòng chính thức)",
            TrangThaiPhieuKhiTraLoi = "Chính thức", TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
        });

        var canReadRestricted = scope.Role is AiRole.ChuTrai or AiRole.QuanLy;
        foreach (var row in details.OrderByDescending(d => d.PhatSinhLuc).ThenByDescending(d => d.ChiTietId)
                     .DistinctBy(d => d.PhieuId).Take(4))
        {
            var canReadTicket = canReadRestricted || row.LoaiPhieu is LoaiPhieuConstants.ChamSoc or LoaiPhieuConstants.CanMau;
            sources.Add(new()
            {
                ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.Phieu,
                LoId = row.LoId, MaLoKhiTraLoi = row.MaLo, Ngay = row.PhatSinhLuc.Date,
                Nguon = TicketTypeLabel(row.LoaiPhieu),
                PhieuId = canReadTicket ? row.PhieuId : null,
                MaPhieuKhiTraLoi = canReadTicket ? row.MaPhieu : null,
                TrangThaiPhieuKhiTraLoi = "Chính thức", TrangThaiNhatKyKhiTraLoi = "Không áp dụng"
            });
        }
    }

    private IQueryable<Models.ApplicationUser> BuildPermittedUsersQuery(AiScope scope, List<long> lotIds)
    {
        var users = context.Users.AsNoTracking();
        if (scope.Role == AiRole.NhanVien)
            return users.Where(u => u.Id == scope.UserId);
        if (scope.Role != AiRole.ChuTrai || scope.Mode != PhamViAIConstants.HeThong)
            return users.Where(u => context.PhanCongs.Any(a => a.NguoiDungId == u.Id &&
                lotIds.Contains(a.LoId) && a.TuLuc <= scope.ResolvedAt));
        return users;
    }

    private async Task<List<CandidateUser>> FindQuotedPeopleInScopeAsync(
        AiScope scope, List<long> lotIds, string targetName, CancellationToken ct)
    {
        var rows = await BuildPermittedUsersQuery(scope, lotIds)
            .Select(u => new { u.Id, u.HoTen, u.DangHoatDong })
            .ToListAsync(ct);
        return rows
            .Select(u => new CandidateUser(u.Id, u.HoTen, u.DangHoatDong, AiQuestionAnalyzer.Normalize(u.HoTen)))
            .Where(u => u.NormalizedName == targetName)
            .Take(2)
            .ToList();
    }

    private async Task<List<CandidateUser>> FindUnquotedPeopleInScopeAsync(
        AiScope scope, List<long> lotIds, string normalizedQuestion, CancellationToken ct)
    {
        var padded = " " + normalizedQuestion + " ";
        var hasRoleCue = padded.Contains(" nhan vien ") || padded.Contains(" quan ly ") ||
                         padded.Contains(" anh ") || padded.Contains(" chi ") ||
                         padded.Contains(" tai khoan ") || padded.Contains(" nguoi dung ") ||
                         padded.Contains(" nguoi phu trach ") || padded.Contains(" nguoi lap ") ||
                         padded.Contains(" cua ");
        if (!hasRoleCue) return [];

        var rows = await BuildPermittedUsersQuery(scope, lotIds)
            .Select(u => new { u.Id, u.HoTen, u.DangHoatDong })
            .ToListAsync(ct);

        var candidates = rows
            .Select(u => new CandidateUser(u.Id, u.HoTen, u.DangHoatDong, AiQuestionAnalyzer.Normalize(u.HoTen)))
            .Where(u => u.NormalizedName.Length >= 4)
            .ToList();

        // Ưu tiên khớp chính xác cả họ tên đầy đủ (theo ranh giới từ)
        var exact = candidates
            .Where(u => padded.Contains(" " + u.NormalizedName + " ", StringComparison.Ordinal))
            .ToList();
        if (exact.Count > 0) return exact;

        // Nếu chưa khớp họ tên đầy đủ, thử khớp tên gọi sau từ khóa "anh/chị/nhân viên/quản lý ..." (ít nhất 2 từ cuối của họ tên)
        var suffixMatches = candidates.Where(u =>
        {
            var parts = u.NormalizedName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return false;
            var lastTwo = parts[^2] + " " + parts[^1];
            return lastTwo.Length >= 5 && padded.Contains(" " + lastTwo + " ", StringComparison.Ordinal);
        }).ToList();

        return suffixMatches;
    }

    private static bool TryResolveRelativeDateRange(string normalizedQuestion, DateTime today, out DateTime start, out DateTime end)
    {
        var text = " " + normalizedQuestion + " ";
        if (text.Contains(" hom qua "))
        {
            start = end = today.AddDays(-1);
            return true;
        }
        if (text.Contains(" 7 ngay qua ") || text.Contains(" 7 ngay gan day ") || text.Contains(" bay ngay qua "))
        {
            start = today.AddDays(-6);
            end = today;
            return true;
        }
        if (text.Contains(" 30 ngay qua ") || text.Contains(" 30 ngay gan day "))
        {
            start = today.AddDays(-29);
            end = today;
            return true;
        }
        if (text.Contains(" tuan nay "))
        {
            int diff = ((int)today.DayOfWeek + 6) % 7; // Thứ 2 = 0
            start = today.AddDays(-diff);
            end = today;
            return true;
        }
        if (text.Contains(" tuan truoc "))
        {
            int diff = ((int)today.DayOfWeek + 6) % 7;
            var thisMonday = today.AddDays(-diff);
            start = thisMonday.AddDays(-7);
            end = thisMonday.AddDays(-1);
            return true;
        }
        if (text.Contains(" thang truoc "))
        {
            var firstThisMonth = new DateTime(today.Year, today.Month, 1);
            start = firstThisMonth.AddMonths(-1);
            end = firstThisMonth.AddDays(-1);
            return true;
        }
        start = end = default;
        return false;
    }
}
