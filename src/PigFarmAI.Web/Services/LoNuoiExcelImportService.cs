using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Services.Excel;

namespace PigFarmAI.Web.Services;

public sealed class LoNuoiImportPreview
{
    public Guid Token { get; init; }
    public string FileName { get; init; } = "";
    public string SheetName { get; init; } = "";
    public DateTime TaiLenLuc { get; init; } = DateTime.Now;
    public List<string> FileErrors { get; init; } = [];
    public List<LoNuoiImportRow> Rows { get; init; } = [];
    public IReadOnlyDictionary<string, ChuongLookup> NewBarns { get; init; } = new Dictionary<string, ChuongLookup>();

    public int SoHopLe => Rows.Count(r => r.Status == LoNuoiImportStatus.HopLe);
    public int SoDaTonTai => Rows.Count(r => r.Status == LoNuoiImportStatus.DaTonTai);
    public int SoLoi => Rows.Count(r => r.Status == LoNuoiImportStatus.Loi);
    public int SoChuongMoi => Rows.Where(r => r.Status == LoNuoiImportStatus.HopLe).Sum(r => r.NewBarns.Count);
    public int SoLoChuaCoChuong => Rows.Count(r => r.Status == LoNuoiImportStatus.HopLe && !r.SucChua.HasValue);
    public int TongHeoHopLe => Rows.Where(r => r.Status == LoNuoiImportStatus.HopLe).Sum(r => r.SoLuongHeo ?? 0);
    public decimal TongKgHopLe => Rows.Where(r => r.Status == LoNuoiImportStatus.HopLe).Sum(r => r.TongKgGiong ?? 0m);
    public bool CanCommit => FileErrors.Count == 0 && SoHopLe > 0;
}

public sealed class LoNuoiImportResultItem
{
    public int RowNumber { get; init; }
    public string MaLo { get; init; } = "";
    public string MaChuongDaGan { get; init; } = "";
    public long? LoId { get; init; }
    public long? PhieuId { get; init; }
    public string? MaPhieu { get; init; }
    public int SoLuongHeo { get; init; }
    public bool DaGhiSo { get; init; }
    internal byte[]? OpeningVersion { get; set; }
    public IReadOnlyList<ImportedBarn> CreatedBarns { get; internal set; } = [];
    public LoNuoiImportStatus Status { get; init; }
    public string ThongDiep { get; init; } = "";
}

public sealed record ImportedBarn(long Id, string Code, string Name, int Capacity);

public sealed class LoNuoiImportResult
{
    public Guid Token { get; init; }
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
    public string FileName { get; init; } = "";
    public bool XacNhanNgay { get; init; }
    public DateTime ThucHienLuc { get; init; } = DateTime.Now;
    public List<LoNuoiImportResultItem> Items { get; init; } = [];

    public int SoDaTao => Items.Count(i => i.Status == LoNuoiImportStatus.HopLe);
    public int SoBoQua => Items.Count(i => i.Status == LoNuoiImportStatus.DaTonTai);
    public int SoLoi => Items.Count(i => i.Status == LoNuoiImportStatus.Loi);
    public int TongHeoDaNhap => Items.Where(i => i.Status == LoNuoiImportStatus.HopLe).Sum(i => i.SoLuongHeo);
    public int TongHeoDaGhiSo => Items.Where(i => i.DaGhiSo).Sum(i => i.SoLuongHeo);
    public bool CanCancel => !XacNhanNgay && SoDaTao > 0;
}

public interface ILoNuoiExcelImportService
{
    Task<byte[]> BuildTemplateAsync(CancellationToken ct = default);
    Task<LoNuoiImportPreview> PreviewAsync(Stream xlsx, string fileName, string userId, CancellationToken ct = default);
    LoNuoiImportPreview? GetPreview(Guid token, string userId);
    Task<LoNuoiImportResult> CommitAsync(Guid token, string userId, bool xacNhanNgay, CancellationToken ct = default);
    LoNuoiImportResult? GetResult(Guid token, string userId);
    Task<string?> CancelAsync(Guid token, string userId, CancellationToken ct = default);
}

/// <summary>
/// Nhập Excel Sheet 2 (Khởi tạo lô nuôi &amp; nhập heo giống) cho Chủ trại.
/// Quy trình 3 bước: Tải tệp → Xem trước/kiểm tra → Xác nhận ghi (1 transaction).
/// Không thay đổi schema: tận dụng LoNuois, PhieuNghiepVus (MO_LO), ChiTietGhiNhans, SoPhatSinhs, LichSuXuLys.
/// </summary>
public sealed class LoNuoiExcelImportService(
    ApplicationDbContext context,
    ISoPhatSinhService soPhatSinhService,
    IMemoryCache cache,
    ILogger<LoNuoiExcelImportService> logger) : ILoNuoiExcelImportService
{
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(30);
    private static readonly ConcurrentDictionary<string, byte> InFlight = new();

    private static string PreviewKey(Guid token, string userId) => $"excel-lonuoi:preview:{userId}:{token:N}";
    private static string ResultKey(Guid token, string userId) => $"excel-lonuoi:result:{userId}:{token:N}";

    public async Task<byte[]> BuildTemplateAsync(CancellationToken ct = default)
    {
        var chuongs = await context.Chuongs.AsNoTracking()
            .OrderBy(c => c.MaChuong)
            .Select(c => new
            {
                c.MaChuong,
                c.TenChuong,
                c.SucChua,
                c.DangHoatDong,
                LoDangNuoi = c.LoNuois.Where(l => l.DangHoatDong).Select(l => l.MaLo).FirstOrDefault()
            })
            .ToListAsync(ct);

        var dataRows = new List<IReadOnlyList<object?>>
        {
            LoNuoiExcelTemplate.Headers.Cast<object?>().ToList()
        };

        var barnRows = new List<IReadOnlyList<object?>>
        {
            new List<object?> { "MaChuong", "TenChuong", "SucChua", "TrangThai", "CoTheNhapLoMoi" }
        };
        barnRows.AddRange(chuongs.Select(c => (IReadOnlyList<object?>)new List<object?>
        {
            c.MaChuong,
            c.TenChuong,
            c.SucChua,
            c.DangHoatDong ? (c.LoDangNuoi != null ? $"Đang nuôi lô {c.LoDangNuoi}" : "Đang trống") : "Ngưng hoạt động",
            c.DangHoatDong && c.LoDangNuoi == null ? "CÓ" : "KHÔNG"
        }));

        var exampleBarn = chuongs.FirstOrDefault(c => c.DangHoatDong && c.LoDangNuoi == null)?.MaChuong ?? "CH-A1";
        var guideRows = new List<IReadOnlyList<object?>>
        {
            new List<object?> { "Cột", "Bắt buộc", "Định dạng", "Ví dụ", "Ghi chú" },
            new List<object?> { "MaLo", "Có", $"Chữ không dấu, số, - _ . / (tối đa {LoNuoiExcelTemplate.MaxMaLoLength} ký tự)", "LO-2026-A1", "Khóa duy nhất. Nhập lại mã đã có sẽ được BỎ QUA (không tạo trùng)." },
            new List<object?> { "MaChuong", "Không", "Mã chuồng, phân cách bằng dấu phẩy", exampleBarn, "Mã chưa có sẽ được tạo. Dùng sheet ChuongMoi để chỉ định tên và sức chứa thực tế." },
            new List<object?> { "NgayNhapDan", "Có", "dd/MM/yyyy", DateTime.Today.ToString("dd/MM/yyyy"), "Không được ở tương lai. Cột đã định dạng Text để tránh Excel đảo ngày/tháng." },
            new List<object?> { "SoLuongHeo", "Có", $"Số nguyên từ 1 đến {LoNuoiExcelTemplate.MaxOpeningPigs} con/lô", 95, "Nếu có chuồng, số heo cũng phải nằm trong tổng sức chứa." },
            new List<object?> { "TongKgGiong", "Có", "Từ 0,1 đến 1.000.000 kg, tối đa 3 chữ số thập phân", 2090.5m, "Hệ thống tự tính trọng lượng bình quân = TongKgGiong / SoLuongHeo." },
            new List<object?> { "NguonGiong", "Không", "Văn bản ≤ 200 ký tự", "Trại giống CP Củ Chi", "" },
            new List<object?> { "GhiChu", "Không", "Văn bản ≤ 900 ký tự", "Heo đều, đã tiêm vaccine úm", "" },
            new List<object?> { "", "", "", "", "" },
            new List<object?> { "QUY TRÌNH", "", "", "", "" },
            new List<object?> { "1", "Điền lô trong sheet 2_KhoiTaoLoNuoi từ dòng 2. Có thể khai báo thông tin chuồng mới trong sheet ChuongMoi.", "", "", "" },
            new List<object?> { "2", "Tải tệp lên tại menu Nhập Excel lô nuôi → hệ thống hiển thị bảng xem trước.", "", "", "" },
            new List<object?> { "3", "Kiểm tra dòng Hợp lệ / Đã tồn tại / Lỗi → bấm Xác nhận nhập dữ liệu.", "", "", "" },
            new List<object?> { "4", "Mỗi dòng hợp lệ tạo: Hồ sơ lô + Phiếu mở đàn ML-{MaLo} (+ ghi Sổ phát sinh nếu duyệt ngay).", "", "", "" }
        };

        return SimpleXlsxWriter.Build(
        [
            new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.DataSheetName, dataRows,
                [18, 14, 16, 14, 16, 30, 40], TextColumns: [0, 1, 2]),
            new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.NewBarnSheetName,
                [LoNuoiExcelTemplate.NewBarnHeaders.Cast<object?>().ToArray()], [18, 32, 14], TextColumns: [0, 1]),
            new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.BarnSheetName, barnRows, [14, 32, 12, 26, 16]),
            new SimpleXlsxWriter.SheetSpec(LoNuoiExcelTemplate.GuideSheetName, guideRows, [16, 60, 40, 24, 70])
        ]);
    }

    public async Task<LoNuoiImportPreview> PreviewAsync(Stream xlsx, string fileName, string userId, CancellationToken ct = default)
    {
        var token = Guid.NewGuid();
        List<LoNuoiImportRow> rows = [];
        var fileErrors = new List<string>();
        var newBarns = new Dictionary<string, ChuongLookup>(StringComparer.OrdinalIgnoreCase);
        string sheetName = "";

        try
        {
            var (name, sheetRows) = SimpleXlsxReader.ReadSheet(xlsx, LoNuoiExcelTemplate.DataSheetName, LoNuoiExcelTemplate.MaxDataRows);
            sheetName = name;
            (rows, fileErrors) = LoNuoiExcelParser.Parse(sheetRows);
            xlsx.Position = 0;
            var (_, barnRows) = SimpleXlsxReader.ReadSheet(xlsx, LoNuoiExcelTemplate.NewBarnSheetName,
                LoNuoiExcelTemplate.MaxDataRows, optional: true);
            newBarns = LoNuoiExcelParser.ParseNewBarns(barnRows, fileErrors);
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException)
        {
            fileErrors.Add(ex is System.Xml.XmlException ? "Nội dung tệp Excel bị lỗi cấu trúc, không đọc được." : ex.Message);
        }

        if (fileErrors.Count == 0)
            await ValidateAgainstDatabaseAsync(rows, newBarns, ct);

        var preview = new LoNuoiImportPreview
        {
            Token = token,
            FileName = Path.GetFileName(fileName),
            SheetName = sheetName,
            FileErrors = fileErrors,
            Rows = rows,
            NewBarns = newBarns
        };

        if (preview.CanCommit)
            cache.Set(PreviewKey(token, userId), preview, PreviewLifetime);

        return preview;
    }

    public LoNuoiImportPreview? GetPreview(Guid token, string userId) =>
        cache.TryGetValue(PreviewKey(token, userId), out LoNuoiImportPreview? p) ? p : null;

    public LoNuoiImportResult? GetResult(Guid token, string userId) =>
        cache.TryGetValue(ResultKey(token, userId), out LoNuoiImportResult? r) ? r : null;

    public async Task<LoNuoiImportResult> CommitAsync(Guid token, string userId, bool xacNhanNgay, CancellationToken ct = default)
    {
        var key = PreviewKey(token, userId);

        // Chống bấm "Xác nhận" 2 lần đồng thời
        if (!InFlight.TryAdd(key, 0))
            return Fail(token, "Phiên nhập này đang được xử lý. Vui lòng chờ trong giây lát.");

        try
        {
            var existingResult = GetResult(token, userId);
            if (existingResult != null) return existingResult; // Đã xử lý trước đó -> trả lại kết quả, không ghi lặp

            var preview = GetPreview(token, userId);
            if (preview == null)
                return Fail(token, "Phiên xem trước đã hết hạn (30 phút) hoặc đã được xử lý. Vui lòng tải lại tệp Excel.");

            var rows = preview.Rows.Select(r => r.CloneForRevalidation()).ToList();
            var items = new List<LoNuoiImportResultItem>();

            var strategy = context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                items.Clear();
                context.ChangeTracker.Clear();

                await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
                await FarmCapacity.LockAsync(context, ct);

                // Khóa các chuồng liên quan để tránh người khác tạo lô cùng lúc (BR-01)
                var maChuongs = rows.SelectMany(r => r.BarnCodes.Append(r.MaChuong)).Where(code => code.Length > 0).Distinct().ToList();
                var chuongIds = await context.Chuongs.Where(c => maChuongs.Contains(c.MaChuong)).Select(c => c.ChuongId).ToListAsync(ct);
                foreach (var id in chuongIds.OrderBy(i => i))
                {
                    await context.Database.ExecuteSqlRawAsync(
                        "SELECT ChuongId FROM Chuongs WITH (UPDLOCK, HOLDLOCK) WHERE ChuongId = {0}", new object[] { id }, ct);
                }

                // Kiểm tra lại với dữ liệu mới nhất ngay trong transaction
                await ValidateAgainstDatabaseAsync(rows, preview.NewBarns, ct);

                var now = DateTime.Now;
                foreach (var row in rows)
                {
                    if (row.Status != LoNuoiImportStatus.HopLe)
                    {
                        items.Add(ToItem(row, null, null, row.Status == LoNuoiImportStatus.DaTonTai
                            ? "Đã tồn tại – bỏ qua, giữ nguyên số liệu."
                            : string.Join(" ", row.Errors)));
                        continue;
                    }

                    var ngayNhap = row.NgayNhapDan!.Value.Date;
                    var lo = new LoNuoi
                    {
                        Chuongs = await context.Chuongs.Where(c => row.ChuongIds.Contains(c.ChuongId)).ToListAsync(ct),
                        MaLo = row.MaLo,
                        GhiChu = row.GhiChu,
                        NgayTao = ngayNhap,
                        DangHoatDong = true
                    };
                    foreach (var barn in row.NewBarns)
                    {
                        lo.Chuongs.Add(new Chuong
                        {
                            MaChuong = barn.MaChuong,
                            TenChuong = barn.TenChuong,
                            SucChua = barn.SucChua
                        });
                    }
                    context.LoNuois.Add(lo);
                    await context.SaveChangesAsync(ct);

                    var ghiSoNgay = xacNhanNgay;
                    var phieu = new PhieuNghiepVu
                    {
                        MaPhieu = row.MaPhieu,
                        LoId = lo.LoId,
                        NguoiLapId = userId,
                        LoaiPhieu = LoaiPhieuConstants.MoLo,
                        TaoLuc = now,
                        TrangThai = ghiSoNgay ? TrangThaiPhieuConstants.ChinhThuc : TrangThaiPhieuConstants.ChoXacNhan,
                        BenNhan = row.NguonGiong,
                        GhiChu = Truncate($"[Nhập Excel: {preview.FileName} – dòng {row.RowNumber}] {row.GhiChu}".Trim(), 1000),
                        SucChuaTaiMo = row.SucChua,
                        MaNguonNgoai = $"{TicketSemantics.ExcelSourcePrefix}{token:N}:R{row.RowNumber}",
                        RequestKey = Guid.NewGuid(),
                        NguoiXacNhanId = ghiSoNgay ? userId : null,
                        XacNhanLuc = ghiSoNgay ? now : null
                    };
                    phieu.ChiTietGhiNhans.Add(new ChiTietGhiNhan
                    {
                        STT = 1,
                        LoaiGhiNhan = LoaiGhiNhanConstants.MoDan,
                        PhatSinhLuc = ngayNhap,
                        SoCon = row.SoLuongHeo,
                        SoKg = row.TongKgGiong,
                        NoiDung = Truncate(
                            $"Mở đàn ban đầu {row.SoLuongHeo} con, tổng {row.TongKgGiong:N1} kg (Bình quân {row.TrongLuongBinhQuan:N2} kg/con)." +
                            (row.NguonGiong != null ? $" Nguồn giống: {row.NguonGiong}." : "") +
                            " Nguồn: nhập Excel.", 1000)
                    });
                    context.PhieuNghiepVus.Add(phieu);
                    await context.SaveChangesAsync(ct);

                    await soPhatSinhService.AddAuditLogAsync(userId, phieu.PhieuId,
                        ghiSoNgay ? LichSuHanhDongConstants.PheDuyet : LichSuHanhDongConstants.TaoMoi,
                        ghiSoNgay
                            ? $"Nhập Excel: tạo lô {lo.MaLo} và xác nhận chính thức phiếu mở đàn {phieu.MaPhieu} ({row.SoLuongHeo} con)."
                            : $"Nhập Excel: tạo lô {lo.MaLo} và phiếu mở đàn {phieu.MaPhieu} ({row.SoLuongHeo} con), chờ Chủ trại xác nhận.");

                    if (ghiSoNgay)
                    {
                        var (ok, err) = await soPhatSinhService.PostApprovedPhieuAsync(phieu.PhieuId, userId);
                        if (!ok) throw new InvalidOperationException($"Dòng {row.RowNumber} ({row.MaLo}): {err}");
                    }

                    items.Add(ToItem(row, lo.LoId, phieu.PhieuId, ghiSoNgay
                        ? $"Đã tạo lô và ghi sổ +{row.SoLuongHeo} con."
                        : "Đã tạo lô, phiếu mở đàn chờ phê duyệt.", ghiSoNgay,
                        string.Join(", ", lo.Chuongs.Select(c => c.MaChuong).OrderBy(code => code))));
                    items[^1].OpeningVersion = phieu.RowVersion;
                    var existingBarnIds = row.ChuongIds.ToHashSet();
                    items[^1].CreatedBarns = lo.Chuongs.Where(c => !existingBarnIds.Contains(c.ChuongId))
                        .Select(c => new ImportedBarn(c.ChuongId, c.MaChuong, c.TenChuong, c.SucChua)).ToArray();
                }

                var created = items.Count(i => i.Status == LoNuoiImportStatus.HopLe);
                await soPhatSinhService.AddAuditLogAsync(userId, null, LichSuHanhDongConstants.NhapExcel,
                    Truncate($"Nhập Excel '{preview.FileName}': tạo {created} lô ({items.Where(i => i.Status == LoNuoiImportStatus.HopLe).Sum(i => i.SoLuongHeo)} con), " +
                             $"bỏ qua {items.Count(i => i.Status == LoNuoiImportStatus.DaTonTai)} lô đã tồn tại, " +
                             $"{items.Count(i => i.Status == LoNuoiImportStatus.Loi)} dòng lỗi. Chế độ: {(xacNhanNgay ? "duyệt chính thức ngay" : "chờ phê duyệt")}.", 1000));

                await context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            });

            var result = new LoNuoiImportResult
            {
                Token = token,
                Success = true,
                FileName = preview.FileName,
                XacNhanNgay = xacNhanNgay,
                Items = items
            };

            cache.Remove(key);
            cache.Set(ResultKey(token, userId), result, PreviewLifetime);
            logger.LogInformation("User {UserId} imported {Count} batches from Excel {File}.", userId, result.SoDaTao, preview.FileName);
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Excel batch import failed for user {UserId}.", userId);
            context.ChangeTracker.Clear();
            return Fail(token, "Không thể ghi dữ liệu, toàn bộ thao tác đã được hoàn tác (không có dữ liệu nào bị ghi dở). Chi tiết: " +
                               (ex.InnerException?.Message ?? ex.Message));
        }
        finally
        {
            InFlight.TryRemove(key, out _);
        }
    }

    public async Task<string?> CancelAsync(Guid token, string userId, CancellationToken ct = default)
    {
        var key = ResultKey(token, userId);
        if (!InFlight.TryAdd(key, 0)) return "Lần nhập đang được xử lý.";
        try
        {
            var result = GetResult(token, userId);
            if (result?.CanCancel != true) return "Lần nhập đã hết hạn hoặc không thể hủy.";
            var items = result.Items.Where(i => i.LoId.HasValue && i.PhieuId.HasValue).OrderBy(i => i.LoId).ToList();
            await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var batches = new List<LoNuoi>();
            var tickets = new List<PhieuNghiepVu>();
            foreach (var item in items)
            {
                var loId = item.LoId!.Value;
                var ticketId = item.PhieuId!.Value;
                await context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT LoId FROM LoNuois WITH (UPDLOCK, HOLDLOCK) WHERE LoId = {loId}", ct);
                var batch = await context.LoNuois.FindAsync([loId], ct);
                var ticket = await context.PhieuNghiepVus.FindAsync([ticketId], ct);
                if (batch == null || batch.MaLo != item.MaLo || !batch.DangHoatDong ||
                    ticket == null || ticket.LoId != loId || ticket.NguoiLapId != userId ||
                    !TicketSemantics.IsExcelOpening(ticket) ||
                    ticket.MaNguonNgoai != $"{TicketSemantics.ExcelSourcePrefix}{token:N}:R{item.RowNumber}" ||
                    ticket.TrangThai != TrangThaiPhieuConstants.ChoXacNhan ||
                    item.OpeningVersion == null || ticket.RowVersion == null ||
                    !item.OpeningVersion.SequenceEqual(ticket.RowVersion) ||
                    await context.SoPhatSinhs.AnyAsync(s => s.PhieuCanCuId == ticketId, ct) ||
                    await BatchDeletionGuard.HasActivityAsync(context, loId, ct, ticketId))
                {
                    return $"Không thể hủy vì lô {item.MaLo} hoặc phiếu mở đàn đã thay đổi hay có hồ sơ liên quan.";
                }
                batches.Add(batch);
                tickets.Add(ticket);
            }

            context.PhieuNghiepVus.RemoveRange(tickets);
            context.LoNuois.RemoveRange(batches);
            await context.SaveChangesAsync(ct);

            var removedBarns = 0;
            foreach (var created in items.SelectMany(i => i.CreatedBarns).OrderBy(b => b.Id))
            {
                var barn = await context.Chuongs.SingleOrDefaultAsync(c =>
                    c.ChuongId == created.Id && c.MaChuong == created.Code && c.TenChuong == created.Name &&
                    c.SucChua == created.Capacity && c.DangHoatDong && !c.LoNuois.Any(), ct);
                if (barn == null) continue;
                context.Chuongs.Remove(barn);
                removedBarns++;
            }
            await soPhatSinhService.AddAuditLogAsync(userId, null, "HUY_NHAP_EXCEL",
                Truncate($"Hủy nhập Excel '{result.FileName}' ({token:N}): xóa {batches.Count} lô, {tickets.Count} phiếu chờ duyệt và {removedBarns} chuồng mới.", 1000));
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            cache.Remove(key);
            return null;
        }
        catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException or PeriodLockedException)
        {
            logger.LogWarning(ex, "Excel import cancellation failed for {Token}.", token);
            return "Không thể hủy lần nhập vì dữ liệu đã thay đổi hoặc kỳ đã khóa.";
        }
        finally { InFlight.TryRemove(key, out _); }
    }

    private async Task ValidateAgainstDatabaseAsync(List<LoNuoiImportRow> rows,
        IReadOnlyDictionary<string, ChuongLookup> newBarns, CancellationToken ct)
    {
        var chuongs = await context.Chuongs.AsNoTracking()
            .Select(c => new ChuongLookup(
                c.ChuongId,
                c.MaChuong,
                c.TenChuong,
                c.SucChua,
                c.DangHoatDong,
                c.LoNuois.Where(l => l.DangHoatDong).Select(l => l.MaLo).FirstOrDefault()))
            .ToListAsync(ct);
        var chuongMap = chuongs
            .GroupBy(c => c.MaChuong.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var (code, barn) in newBarns)
            chuongMap.TryAdd(code, barn);

        var maLos = rows.Select(r => r.MaLo).Where(m => m.Length > 0).Distinct().ToList();
        var maPhieus = maLos.Select(LoNuoiExcelTemplate.BuildMaPhieu).ToList();

        var existingMaLo = new HashSet<string>(
            maLos.Count == 0 ? [] : await context.LoNuois.AsNoTracking().Where(l => maLos.Contains(l.MaLo)).Select(l => l.MaLo).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);
        var existingMaPhieu = new HashSet<string>(
            maPhieus.Count == 0 ? [] : await context.PhieuNghiepVus.AsNoTracking().Where(p => maPhieus.Contains(p.MaPhieu)).Select(p => p.MaPhieu).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var limit = await FarmCapacity.GetLimitAsync(context, ct);
        var remainingCapacity = Math.Max(0, limit - chuongs.Where(c => c.DangHoatDong).Sum(c => (long)c.SucChua));
        LoNuoiImportValidator.Validate(rows, chuongMap, existingMaLo, existingMaPhieu, DateTime.Now, remainingCapacity);
    }

    private static LoNuoiImportResultItem ToItem(LoNuoiImportRow row, long? loId, long? phieuId, string message,
        bool daGhiSo = false, string maChuongDaGan = "") => new()
    {
        RowNumber = row.RowNumber,
        MaLo = row.MaLo,
        MaChuongDaGan = maChuongDaGan,
        LoId = loId,
        PhieuId = phieuId,
        MaPhieu = phieuId.HasValue ? row.MaPhieu : null,
        SoLuongHeo = row.SoLuongHeo ?? 0,
        DaGhiSo = daGhiSo,
        Status = row.Status,
        ThongDiep = message
    };

    private static LoNuoiImportResult Fail(Guid token, string message) => new()
    {
        Token = token,
        Success = false,
        ErrorMessage = message
    };

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
