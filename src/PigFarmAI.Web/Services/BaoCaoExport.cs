using System.Globalization;
using System.Text;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services.Excel;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace PigFarmAI.Web.Services;

internal static class BaoCaoExport
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly Lazy<byte[]> FontBytes = new(() =>
    {
        using var font = typeof(BaoCaoExport).Assembly.GetManifestResourceStream("PigFarmAI.Reports.DejaVuSans.ttf")
            ?? throw new InvalidOperationException("Thiếu phông chữ báo cáo.");
        using var buffer = new MemoryStream();
        font.CopyTo(buffer);
        return buffer.ToArray();
    });

    private static readonly string[] Headers =
    [
        "Mã lô", "Chuồng", "Trạng thái", "Tồn đầu", "Mở đàn", "Chết", "Xuất", "Tồn cuối",
        "Cám (kg)", "Xuất (kg)", "Tỷ lệ sống (%)", "ADG (g/con/ngày)", "FCR (kg/kg)"
    ];

    private static IReadOnlyList<object?> Cells(BaoCaoLoItemViewModel item) =>
    [
        item.MaLo, string.Join(" - ", new[] { item.MaChuong, item.TenChuong }.Where(s => !string.IsNullOrWhiteSpace(s))),
        item.DangHoatDong ? "Đang nuôi" : "Đã kết thúc",
        item.TonDauKy, item.SoMoDan, item.SoChet, item.SoXuatBan, item.TonHienTai,
        item.TongCamKg, item.TongKgXuatBan, item.TyLeSong, item.AdgGramNgay, item.Fcr
    ];

    private static readonly string[] ExcelHeaders =
    [
        "Mã lô", "Chuồng", "Trạng thái", "Tồn đầu", "Mở đàn", "Chết", "Xuất", "Tồn cuối",
        "Cám (kg)", "Xuất (kg)", "Tỷ lệ sống (%)", "ADG (g/con/ngày)", "FCR (kg/kg)",
        "Doanh thu (VNĐ)", "Tổng chi phí (VNĐ)", "Lời / Lỗ (VNĐ)"
    ];

    private static IReadOnlyList<object?> ExcelCells(BaoCaoLoItemViewModel item) =>
    [
        item.MaLo, string.Join(" - ", new[] { item.MaChuong, item.TenChuong }.Where(s => !string.IsNullOrWhiteSpace(s))),
        item.DangHoatDong ? "Đang nuôi" : "Đã kết thúc",
        item.TonDauKy, item.SoMoDan, item.SoChet, item.SoXuatBan, item.TonHienTai,
        item.TongCamKg, item.TongKgXuatBan, item.TyLeSong, item.AdgGramNgay, item.Fcr,
        item.DoanhThu, item.TongChiPhi, item.LoiNhuan
    ];

    public static byte[] Excel(BaoCaoTongHopViewModel report)
    {
        List<IReadOnlyList<object?>> rows = [ExcelHeaders];
        rows.AddRange(report.Items.Select(ExcelCells));
        return SimpleXlsxWriter.Build([
            new("Tổng hợp", [
                ["Chỉ tiêu", "Giá trị"],
                ["Kỳ báo cáo", PeriodLabel(report)],
                ["Trạng thái lô", StatusLabel(report)],
                ["Số lô", report.TongSoLo],
                ["Tồn đầu kỳ", report.Items.Sum(i => i.TonDauKy)],
                ["Mở đàn", report.TongMoDan], ["Chết", report.TongChet], ["Xuất (con)", report.TongXuatBan],
                ["Tồn cuối kỳ", report.TongTonHienTai], ["Cám (kg)", report.TongCamKg],
                ["Xuất (kg)", report.TongKgXuatBan], ["Tỷ lệ sống (%)", report.TyLeSongChung],
                ["ADG (g/con/ngày)", report.AdgBinhQuanToanTrai], ["FCR (kg/kg)", report.FcrBinhQuanToanTrai],
                ["Tổng doanh thu (VNĐ)", report.TongDoanhThu],
                ["Tổng chi phí (VNĐ)", report.TongChiPhi],
                ["Tổng lời / lỗ (VNĐ)", report.TongLoiNhuan]
            ], [28, 50]),
            new("Theo lô", rows, [18, 32, 16, 12, 12, 11, 11, 12, 13, 13, 16, 18, 13, 18, 18, 18])
        ]);
    }

    public static byte[] Pdf(BaoCaoTongHopViewModel report)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddTrueTypeFont(FontBytes.Value);
        // Keep enough room for Vietnamese labels and right-aligned numeric data.
        double[] widths = [85, 151, 77, 45, 43, 29, 33, 44, 58, 61, 62, 64, 50];
        var headers = (string[])Headers.Clone();
        headers[10] = "Sống (%)";
        headers[11] = "ADG (g/ngày)";
        headers[12] = "FCR";
        const int rowsPerPage = 21;
        var pageCount = Math.Max(1, (report.Items.Count + rowsPerPage - 1) / rowsPerPage);
        for (int pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var page = builder.AddPage(PageSize.A4, isPortrait: false);
            page.SetTextAndFillColor(6, 75, 59);
            page.AddText("PigFarmAI  |  Báo cáo tổng hợp theo lô", 19, new PdfPoint(20, 552), font);
            page.ResetColor();
            page.AddText($"{PeriodLabel(report)}  |  {StatusLabel(report)}  |  {report.TongSoLo} lô",
                10, new PdfPoint(20, 530), font);
            page.AddText($"Tồn đầu {report.Items.Sum(i => i.TonDauKy):N0}   ·   Mở đàn {report.TongMoDan:N0}   ·   " +
                $"Chết {report.TongChet:N0}   ·   Xuất {report.TongXuatBan:N0}   ·   Tồn cuối {report.TongTonHienTai:N0}   ·   Cám {report.TongCamKg:N1} kg" +
                (report.HasFinancialData ? $"   ·   Lời/Lỗ {(report.TongLoiNhuan >= 0 ? "+" : "")}{report.TongLoiNhuan:N0} đ" : ""),
                9.5, new PdfPoint(20, 511), font);

            page.SetTextAndFillColor(6, 75, 59);
            page.SetStrokeColor(6, 75, 59);
            page.DrawRectangle(new PdfPoint(20, 474), widths.Sum(), 23, 0.5, fill: true);
            page.SetTextAndFillColor(255, 255, 255);
            DrawRow(page, font, headers, widths, 482, rightAlignNumbers: false);
            page.ResetColor();

            var y = 461;
            foreach (var item in report.Items.Skip(pageIndex * rowsPerPage).Take(rowsPerPage))
            {
                DrawRow(page, font, Cells(item).Select(FormatCell).ToArray(), widths, y, rightAlignNumbers: true);
                page.SetStrokeColor(215, 224, 221);
                page.DrawLine(new PdfPoint(20, y - 7), new PdfPoint(20 + widths.Sum(), y - 7), 0.4);
                y -= 20;
            }
            if (report.Items.Count == 0)
                page.AddText("Chưa có dữ liệu trong phạm vi lọc.", 10, new PdfPoint(23, y), font);
            page.AddText("Phát sinh tính theo kỳ. Tỷ lệ sống, ADG (g/con/ngày) và FCR (kg/kg) tính lũy kế đến cuối kỳ.", 8, new PdfPoint(20, 25), font);
            page.AddText($"Trang {pageIndex + 1}/{pageCount}", 8, new PdfPoint(755, 25), font);
        }
        return builder.Build();
    }

    private static void DrawRow(PdfPageBuilder page, PdfDocumentBuilder.AddedFont font,
        IReadOnlyList<string> values, double[] widths, double baseline, bool rightAlignNumbers)
    {
        const double size = 8;
        var x = 20d;
        for (var i = 0; i < widths.Length; i++)
        {
            var value = new string(values[i].Select(c => char.IsControl(c) ? ' ' : c).ToArray())
                .Normalize(NormalizationForm.FormC);
            if (value.Length == 0)
            {
                x += widths[i];
                continue;
            }
            var text = value;
            double Measure(string candidate) => page.MeasureText(candidate, size, new PdfPoint(0, 0), font)
                .Max(l => l.EndBaseLine.X);
            var available = widths[i] - 8;
            var measured = Measure(text);
            if (measured > available)
            {
                var length = text.Length;
                do
                {
                    length -= length >= 2 && char.IsSurrogatePair(value, length - 2) ? 2 : 1;
                    text = value[..length] + "…";
                    measured = Measure(text);
                } while (measured > available && length > 0);
            }
            var left = rightAlignNumbers && i >= 3 ? x + widths[i] - 4 - measured : x + 4;
            page.AddText(text, size, new PdfPoint(left, baseline), font);
            x += widths[i];
        }
    }

    private static string FormatCell(object? value) => value switch
    {
        null => "—",
        decimal number => number.ToString("0.##", Vietnamese),
        double number => number.ToString("0.#", Vietnamese),
        _ => Convert.ToString(value, Vietnamese) ?? ""
    };

    private static string PeriodLabel(BaoCaoTongHopViewModel report) => (report.TuNgay, report.DenNgay) switch
    {
        ({ } start, { } end) => $"{start:dd/MM/yyyy} – {end:dd/MM/yyyy}",
        ({ } start, null) => $"Từ {start:dd/MM/yyyy} đến hôm nay",
        (null, { } end) => $"Đến hết {end:dd/MM/yyyy}",
        _ => "Toàn kỳ"
    };

    private static string StatusLabel(BaoCaoTongHopViewModel report) => report.TrangThaiFilter switch
    {
        "active" => "Đang nuôi",
        "closed" => "Đã kết thúc",
        _ => "Mọi trạng thái"
    };
}
