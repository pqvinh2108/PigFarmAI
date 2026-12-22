using PigFarmAI.Web.Models.Constants;

namespace PigFarmAI.Web.Services.Excel;

public static class TaiChinhLoExcelTemplate
{
    public const string ExpenseSheetName = "ChiPhiLo";
    public const string RevenueSheetName = "DoanhThuVaGiong";
    public const string GuideSheetName = "HuongDan";
    public const int MaxExpenseRows = 500;

    public static readonly string[] ExpenseHeaders =
        ["NgayPhatSinh", "LoaiChiPhi", "NoiDung", "SoLuongBao", "KgMoiBao", "DonGiaBao", "ThanhTien", "GhiChu"];

    public static readonly string[] RevenueHeaders =
        ["SoKgBan", "DonGiaBanKg", "TienBanHeo", "TienGiong", "GhiChu"];
}

public sealed record TaiChinhParsedExpenseRow(
    int RowNumber,
    DateTime NgayPhatSinh,
    string LoaiChiPhi,
    string NoiDung,
    decimal? SoLuongBao,
    decimal? KgMoiBao,
    decimal? DonGia,
    decimal ThanhTien,
    string? GhiChu);

public sealed record TaiChinhParsedRevenue(
    decimal? SoKgBan,
    decimal? DonGiaBanKg,
    decimal? TienBanHeo,
    decimal? TienGiong,
    string? GhiChu);

public sealed record TaiChinhExcelParseResult(
    List<TaiChinhParsedExpenseRow> Expenses,
    TaiChinhParsedRevenue? Revenue,
    List<string> Errors);

public static class TaiChinhLoExcelService
{
    public static byte[] BuildTemplate(string? maLo = null, decimal? defaultSoldKg = null)
    {
        var today = DateTime.Today;
        var kgBanMau = defaultSoldKg is > 0 ? Math.Round(defaultSoldKg.Value, 1) : 1200m;
        var donGiaBanMau = 65000m;
        var tienBanMau = Math.Round(kgBanMau * donGiaBanMau, 0);
        var lotNote = string.IsNullOrWhiteSpace(maLo) ? "Mẫu dữ liệu tham khảo" : $"Mẫu nhập liệu cho lô {maLo}";

        var expenseRows = new List<IReadOnlyList<object?>>
        {
            TaiChinhLoExcelTemplate.ExpenseHeaders.Cast<object?>().ToList(),
            new object?[] { today.AddDays(-20).ToString("dd/MM/yyyy"), LoaiChiPhiConstants.Cam, "Cám heo tập ăn đợt 1", 15m, 25m, 330000m, 4950000m, "Đại lý A - giá đợt 1" },
            new object?[] { today.AddDays(-10).ToString("dd/MM/yyyy"), LoaiChiPhiConstants.Cam, "Cám heo thịt đợt 2 (giá mới)", 25m, 25m, 355000m, 8875000m, "Đại lý A - giá tăng" },
            new object?[] { today.AddDays(-8).ToString("dd/MM/yyyy"), LoaiChiPhiConstants.ChuaBenh, "Thuốc kháng sinh + vitamin trị ho", null, null, null, 1250000m, "Điều trị 3 ngày" },
            new object?[] { today.AddDays(-3).ToString("dd/MM/yyyy"), LoaiChiPhiConstants.NhanCong, "Công thuê nhân viên chăm sóc chuồng", null, null, null, 3500000m, "Công theo lô/tháng" },
            new object?[] { today.AddDays(-1).ToString("dd/MM/yyyy"), LoaiChiPhiConstants.Khac, "Tiền điện, nước, sát trùng, trấu lót", null, null, null, 850000m, lotNote }
        };

        var revenueRows = new List<IReadOnlyList<object?>>
        {
            TaiChinhLoExcelTemplate.RevenueHeaders.Cast<object?>().ToList(),
            new object?[] { kgBanMau, donGiaBanMau, tienBanMau, 18000000m, "Sửa lại theo số tiền thực bán và tiền giống của lô (hoặc xóa dòng nếu chỉ nhập chi phí)" }
        };

        var guideRows = new List<IReadOnlyList<object?>>
        {
            new object?[] { "Sheet / Cột", "Bắt buộc", "Định dạng / Giá trị hợp lệ", "Ghi chú" },
            new object?[] { "Sheet ChiPhiLo", "Có", "Mỗi dòng là 1 khoản chi phí (tối đa 500 dòng)", "Có thể sửa trực tiếp các dòng ví dụ hoặc xóa điền mới." },
            new object?[] { "NgayPhatSinh", "Có", "dd/MM/yyyy (VD: 14/12/2026)", "Ngày phát sinh / ngày kêu cám." },
            new object?[] { "LoaiChiPhi", "Có", "CAM | CHUA_BENH | NHAN_CONG | KHAC", "CAM: cám; CHUA_BENH: chữa heo bệnh; NHAN_CONG: công thuê NV; KHAC: chi phí khác." },
            new object?[] { "NoiDung", "Có", "Văn bản tối đa 300 ký tự", "Tên đợt cám, tên thuốc, nội dung thuê công..." },
            new object?[] { "SoLuongBao", "Bắt buộc nếu CAM", "Số > 0 (VD: 20 hoặc 12.5)", "Số bao cám ăn được trong lần kêu này." },
            new object?[] { "KgMoiBao", "Không", "Số từ 1 đến 500 (mặc định 25)", "Quy cách kg/bao để quy đổi tổng kg cám đối chiếu sổ." },
            new object?[] { "DonGiaBao", "Bắt buộc nếu CAM", "Số >= 0 (VNĐ/bao)", "Giá mỗi bao cám ở lần kêu đó (giá thay đổi theo từng đợt)." },
            new object?[] { "ThanhTien", "Bắt buộc nếu không phải CAM", "Số > 0 (VNĐ)", "Với CAM: hệ thống ưu tiên tính = SoLuongBao * DonGiaBao nếu có đủ cả 2 cột." },
            new object?[] { "Sheet DoanhThuVaGiong", "Không", "Điền ở dòng 2 để cập nhật tiền bán heo & tiền giống", "Nếu để trống TienBanHeo, hệ thống tự tính = SoKgBan * DonGiaBanKg." }
        };

        return SimpleXlsxWriter.Build(
        [
            new SimpleXlsxWriter.SheetSpec(TaiChinhLoExcelTemplate.ExpenseSheetName, expenseRows,
                [15, 16, 34, 14, 12, 16, 16, 32], TextColumns: [0, 1, 2, 7]),
            new SimpleXlsxWriter.SheetSpec(TaiChinhLoExcelTemplate.RevenueSheetName, revenueRows,
                [14, 16, 18, 18, 48], TextColumns: [4]),
            new SimpleXlsxWriter.SheetSpec(TaiChinhLoExcelTemplate.GuideSheetName, guideRows,
                [22, 22, 34, 52], TextColumns: [0, 1, 2, 3])
        ]);
    }

    public static TaiChinhExcelParseResult ParseWorkbook(Stream xlsx)
    {
        var errors = new List<string>();
        var expenses = new List<TaiChinhParsedExpenseRow>();
        TaiChinhParsedRevenue? revenue = null;

        List<XlsxRow> expenseRows;
        try
        {
            (_, expenseRows) = SimpleXlsxReader.ReadSheet(xlsx, TaiChinhLoExcelTemplate.ExpenseSheetName, TaiChinhLoExcelTemplate.MaxExpenseRows);
        }
        catch (InvalidDataException ex)
        {
            errors.Add(ex.Message);
            return new TaiChinhExcelParseResult(expenses, revenue, errors);
        }

        if (expenseRows.Count > 0)
        {
            var header = expenseRows[0];
            var map = BuildColumnMap(header);
            foreach (var required in new[] { "NgayPhatSinh", "LoaiChiPhi", "NoiDung" })
            {
                if (!map.ContainsKey(LoNuoiExcelParser.NormalizeHeader(required)))
                    errors.Add($"Sheet '{TaiChinhLoExcelTemplate.ExpenseSheetName}' thiếu cột '{required}' ở dòng tiêu đề (dòng {header.RowNumber}).");
            }

            if (errors.Count == 0)
            {
                foreach (var r in expenseRows.Skip(1))
                {
                    var ngay = LoNuoiExcelParser.ParseDate(GetCell(r, map, "NgayPhatSinh"));
                    var rawLoai = GetCell(r, map, "LoaiChiPhi").Value.Trim();
                    var loai = MapExpenseType(rawLoai);
                    var noiDung = GetCell(r, map, "NoiDung").Value.Trim();
                    var soBao = LoNuoiExcelParser.ParseDecimal(GetCell(r, map, "SoLuongBao"));
                    var kgBao = LoNuoiExcelParser.ParseDecimal(GetCell(r, map, "KgMoiBao"));
                    var donGia = LoNuoiExcelParser.ParseDecimal(GetCell(r, map, "DonGiaBao"));
                    var thanhTienRaw = LoNuoiExcelParser.ParseDecimal(GetCell(r, map, "ThanhTien"));
                    var ghiChu = NullIfEmpty(GetCell(r, map, "GhiChu").Value);

                    if (!ngay.HasValue)
                        errors.Add($"Dòng {r.RowNumber}: Ngày phát sinh không hợp lệ (dùng dd/MM/yyyy).");
                    if (loai == null)
                        errors.Add($"Dòng {r.RowNumber}: Loại chi phí '{rawLoai}' không hợp lệ (dùng CAM, CHUA_BENH, NHAN_CONG hoặc KHAC).");
                    if (string.IsNullOrWhiteSpace(noiDung))
                        errors.Add($"Dòng {r.RowNumber}: Thiếu nội dung khoản chi.");
                    else if (noiDung.Length > 300)
                        errors.Add($"Dòng {r.RowNumber}: Nội dung vượt quá 300 ký tự.");

                    decimal? finalBao = null;
                    decimal? finalKgBao = null;
                    decimal? finalDonGia = null;
                    decimal finalTien = 0m;

                    if (loai == LoaiChiPhiConstants.Cam)
                    {
                        if (soBao is null or <= 0 || soBao > 100000m)
                            errors.Add($"Dòng {r.RowNumber}: Khoản CAM cần SoLuongBao > 0.");
                        if (donGia is null or < 0)
                            errors.Add($"Dòng {r.RowNumber}: Khoản CAM cần DonGiaBao >= 0.");
                        if (kgBao.HasValue && (kgBao.Value < 1m || kgBao.Value > 500m))
                            errors.Add($"Dòng {r.RowNumber}: KgMoiBao phải từ 1 đến 500.");

                        if (soBao is > 0 && donGia is >= 0)
                        {
                            finalBao = Math.Round(soBao.Value, 2);
                            finalKgBao = Math.Round(kgBao ?? 25m, 2);
                            finalDonGia = Math.Round(donGia.Value, 0);
                            finalTien = Math.Round(finalBao.Value * finalDonGia.Value, 0);
                        }
                    }
                    else if (loai != null)
                    {
                        if (thanhTienRaw is null or <= 0)
                            errors.Add($"Dòng {r.RowNumber}: Khoản {loai} cần ThanhTien > 0.");
                        else
                            finalTien = Math.Round(thanhTienRaw.Value, 0);
                    }

                    if (ngay.HasValue && loai != null && !string.IsNullOrWhiteSpace(noiDung))
                    {
                        expenses.Add(new TaiChinhParsedExpenseRow(
                            r.RowNumber,
                            ngay.Value,
                            loai,
                            noiDung,
                            finalBao,
                            finalKgBao,
                            finalDonGia,
                            finalTien,
                            ghiChu));
                    }
                }
            }
        }

        if (xlsx.CanSeek) xlsx.Position = 0;
        var (_, revRows) = SimpleXlsxReader.ReadSheet(xlsx, TaiChinhLoExcelTemplate.RevenueSheetName, 20, optional: true);
        if (revRows.Count >= 2)
        {
            var revMap = BuildColumnMap(revRows[0]);
            var row = revRows[1];
            var kgBan = LoNuoiExcelParser.ParseDecimal(GetCell(row, revMap, "SoKgBan"));
            var donGiaBan = LoNuoiExcelParser.ParseDecimal(GetCell(row, revMap, "DonGiaBanKg"));
            var tienBan = LoNuoiExcelParser.ParseDecimal(GetCell(row, revMap, "TienBanHeo"));
            var tienGiong = LoNuoiExcelParser.ParseDecimal(GetCell(row, revMap, "TienGiong"));
            var ghiChu = NullIfEmpty(GetCell(row, revMap, "GhiChu").Value);

            if (kgBan is < 0 || donGiaBan is < 0 || tienBan is < 0 || tienGiong is < 0)
            {
                errors.Add($"Sheet '{TaiChinhLoExcelTemplate.RevenueSheetName}' dòng {row.RowNumber}: Giá trị tiền và khối lượng không được âm.");
            }
            else if (kgBan.HasValue || donGiaBan.HasValue || tienBan.HasValue || tienGiong.HasValue || ghiChu != null)
            {
                revenue = new TaiChinhParsedRevenue(
                    kgBan.HasValue ? Math.Round(kgBan.Value, 2) : null,
                    donGiaBan.HasValue ? Math.Round(donGiaBan.Value, 0) : null,
                    tienBan.HasValue ? Math.Round(tienBan.Value, 0) : null,
                    tienGiong.HasValue ? Math.Round(tienGiong.Value, 0) : null,
                    ghiChu);
            }
        }

        if (errors.Count == 0 && expenses.Count == 0 && revenue == null)
            errors.Add("File Excel chưa có dòng dữ liệu nào trong sheet ChiPhiLo hoặc DoanhThuVaGiong.");

        return new TaiChinhExcelParseResult(expenses, revenue, errors);
    }

    private static Dictionary<string, int> BuildColumnMap(XlsxRow header)
    {
        var map = new Dictionary<string, int>();
        foreach (var kv in header.Cells)
        {
            var key = LoNuoiExcelParser.NormalizeHeader(kv.Value.Value);
            if (!string.IsNullOrEmpty(key) && !map.ContainsKey(key))
                map[key] = kv.Key;
        }
        return map;
    }

    private static XlsxCell GetCell(XlsxRow row, IReadOnlyDictionary<string, int> map, string name)
        => map.TryGetValue(LoNuoiExcelParser.NormalizeHeader(name), out var col) ? row[col] : XlsxCell.Empty;

    private static string? MapExpenseType(string raw)
    {
        var norm = LoNuoiExcelParser.NormalizeHeader(raw);
        return norm switch
        {
            "cam" or "tiencam" or "camthucan" => LoaiChiPhiConstants.Cam,
            "chuabenh" or "tienchuabenh" or "thuoc" or "thuy" => LoaiChiPhiConstants.ChuaBenh,
            "nhancong" or "congnhanvien" or "congthuenhanvien" or "tiencong" => LoaiChiPhiConstants.NhanCong,
            "khac" or "chiphikhac" => LoaiChiPhiConstants.Khac,
            _ => null
        };
    }

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

