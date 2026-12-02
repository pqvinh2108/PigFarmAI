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
        """\b(?:nguoi dung|nhan vien|quan ly|tai khoan|nguoi lap|nguoi phu trach)\s+["“]([^"”]+)["”]""");
    private static readonly Regex TargetCodePattern = new(
        """\b(phieu|lo)\s+(?:ma\s+)?(?:["“]([^"”]+)["”]|([\p{L}\d_-]*[\d_-][\p{L}\d_-]*))(?=$|[\s?!,.;])""",
        RegexOptions.IgnoreCase);
    private static readonly Regex TargetDatePattern = new(
        @"(?<![\w-])(\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}/\d{4})(?![\w-])");

    private async Task<AiContextBundle?> TryBuildTargetedContextAsync(
        AiScope scope, string question, AiQuestionIntent intent, CancellationToken ct)
    {
        var targetName = TargetNamePattern.Match(AiQuestionAnalyzer.Normalize(question)).Groups[1].Value;
        string? ticketCode = null;
        string? lotCode = null;
        // Normalize the labels without changing the original codes used for equality in SQL.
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
        if (targetName.Length == 0 && ticketCode == null && lotCode == null && dateMatches.Count == 0)
            return null;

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

        var lots = context.LoNuois.AsNoTracking().Where(l => scope.LoIds.Contains(l.LoId));
        if (lotCode != null)
            lots = lots.Where(l => l.MaLo == lotCode);
        var lotIds = await lots.Select(l => l.LoId).ToListAsync(ct);
        if (lotCode != null && lotIds.Count == 0)
            return new(null, [], "Không tìm thấy lô trong phạm vi bạn được phép tra cứu.");

        if (lotCode != null && lotIds.Count == 1 && targetName.Length == 0 && ticketCode == null && dates.Count == 0
            && scope.Mode != PhamViAIConstants.ViecCuaToi)
            return await BuildSingleLotAsync(scope with { LoId = lotIds[0], LoIds = lotIds }, intent, ct);

        var from = dates.Count == 0 ? (DateTime?)null : dates[0];
        var to = dates.Count == 0 ? (DateTime?)null : dates[^1].AddDays(1);
        var sb = new StringBuilder("KẾT QUẢ TRA CỨU THEO ĐIỀU KIỆN\n");
        if (from.HasValue && to.HasValue)
            sb.AppendLine($"- Kỳ tra cứu: {from:dd/MM/yyyy}–{to.Value.AddDays(-1):dd/MM/yyyy}.");
        var sources = new List<NguonHoiDapAI>();
        string? personId = null;
        if (targetName.Length > 0)
        {
            var users = context.Users.AsNoTracking();
            if (scope.Role == AiRole.NhanVien)
                users = users.Where(u => u.Id == scope.UserId);
            else if (scope.Role != AiRole.ChuTrai || scope.Mode != PhamViAIConstants.HeThong)
                users = users.Where(u => context.PhanCongs.Any(a => a.NguoiDungId == u.Id &&
                    lotIds.Contains(a.LoId) && a.TuLuc <= scope.ResolvedAt));
            var people = (await users.Select(u => new { u.Id, u.HoTen, u.DangHoatDong }).ToListAsync(ct))
                .Where(u => AiQuestionAnalyzer.Normalize(u.HoTen) == targetName).Take(2).ToList();
            if (people.Count != 1)
                return new(null, [], people.Count == 0
                    ? "Không tìm thấy người phù hợp trong phạm vi tra cứu."
                    : "Có nhiều người cùng tên trong phạm vi tra cứu. Hãy bổ sung mã lô để xác định người cần hỏi.");
            var person = people[0];
            personId = person.Id;
            var roles = await (from ur in context.UserRoles
                               join role in context.Roles on ur.RoleId equals role.Id
                               where ur.UserId == person.Id
                               select role.Name).ToListAsync(ct);
            var personLabel = $"{person.HoTen} | {string.Join(", ", roles.Select(r => RoleDisplayName(r ?? "")))}";
            if (scope.Role == AiRole.ChuTrai && scope.Mode == PhamViAIConstants.HeThong)
                personLabel += person.DangHoatDong ? " | Đang hoạt động" : " | Đã khóa";
            sb.AppendLine($"- {personLabel}");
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
                sb.AppendLine($"  * {a.MaLo} | Từ {a.TuLuc:dd/MM/yyyy HH:mm} | Đến {a.DenLuc:dd/MM/yyyy HH:mm}");
                sources.Add(new() { ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.PhanCong,
                    LoId = a.LoId, MaLoKhiTraLoi = a.MaLo, Ngay = a.TuLuc.Date, Nguon = "Phân công",
                    MaThamChieu = $"PC-{a.PhanCongId}", TrangThaiPhieuKhiTraLoi = "Không áp dụng",
                    TrangThaiNhatKyKhiTraLoi = "Không áp dụng" });
            }
            if (scope.Role == AiRole.ChuTrai && scope.Mode == PhamViAIConstants.HeThong && sources.Count == 0)
                sources.Add(new() { LoaiNguon = LoaiNguonAIConstants.TaiKhoan,
                    Ngay = scope.ResolvedAt.Date, Nguon = "Tài khoản và vai trò",
                    TrangThaiPhieuKhiTraLoi = "Không áp dụng", TrangThaiNhatKyKhiTraLoi = "Không áp dụng" });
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
            var text = AiQuestionAnalyzer.Normalize(question);
            if (ticketCode == null && (text.Contains("cho duyet") || text.Contains("cho xac nhan")))
                tickets = tickets.Where(p => p.TrangThai == TrangThaiPhieuConstants.ChoXacNhan);

            var total = await tickets.CountAsync(ct);
            var items = await tickets.OrderByDescending(p => p.TaoLuc).ThenByDescending(p => p.PhieuId)
                .Take(MaxPendingTickets).Include(p => p.LoNuoi).Include(p => p.NguoiLap).ToListAsync(ct);
            sb.AppendLine($"- Hiển thị {items.Count}/{total} phiếu phù hợp (lọc theo ngày lập).");
            foreach (var p in items)
            {
                var status = TicketStatusLabel(p.TrangThai);
                sb.AppendLine($"  * {p.MaPhieu} | Lô {p.LoNuoi?.MaLo} | {status} | {DisplayName(p.NguoiLap)} | {p.TaoLuc:dd/MM/yyyy HH:mm}");
                sources.Add(new() { ThuTu = sources.Count, LoId = p.LoId, MaLoKhiTraLoi = p.LoNuoi?.MaLo,
                    PhieuId = p.PhieuId, MaPhieuKhiTraLoi = p.MaPhieu, Ngay = p.TaoLuc.Date,
                    Nguon = TicketTypeLabel(p.LoaiPhieu), TrangThaiPhieuKhiTraLoi = status,
                    TrangThaiNhatKyKhiTraLoi = "Không áp dụng" });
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
                sources.Add(new() { ThuTu = sources.Count, LoaiNguon = LoaiNguonAIConstants.NhatKy,
                    LoId = n.LoId, MaLoKhiTraLoi = n.MaLo, Ngay = n.Ngay, Nguon = "Nhật ký ngày",
                    MaThamChieu = $"NK-{n.NhatKyId}", TrangThaiPhieuKhiTraLoi = "Không áp dụng",
                    TrangThaiNhatKyKhiTraLoi = status });
            }
        }

        return sources.Count > 0
            ? new(sb.ToString(), sources)
            : new(null, [], sb.ToString() + "\nKhông có nguồn phù hợp. Tra cứu theo ngày hiện hỗ trợ phiếu, nhật ký và phân công theo tên.");
    }
}
