using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using PigFarmAI.Web.Controllers;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services.AiAssistant;
using PigFarmAI.Web.Services.Excel;

static class TaiChinhLoChecks
{
    public static void Run()
    {
        // 1. Trạng thái trung tính khi lô chưa có dữ liệu tài chính
        var emptyVm = new TaiChinhLoPageViewModel
        {
            TongMoDan = 76,
            TongKgXuatThucTe = 0m,
            HoSo = new HoSoTaiChinhInputModel { LoId = 1, TienGiong = 0m, TienBanHeo = 0m }
        };
        if (emptyVm.HasFinancialData)
            throw new Exception("FAIL: Empty TaiChinhLoPageViewModel should have HasFinancialData = false");
        if (emptyVm.GiaThanhMoiKg != null || emptyVm.TySuatLoiNhuan != null)
            throw new Exception("FAIL: Empty TaiChinhLoPageViewModel should have null GiaThanhMoiKg and TySuatLoiNhuan");
        Console.WriteLine("PASS: TaiChinhLo neutral empty state check");

        // 2. Công thức Lời/Lỗ, Giá thành hòa vốn/kg và Tỷ suất lợi nhuận
        var profitVm = new TaiChinhLoPageViewModel
        {
            TongMoDan = 100,
            TongXuatBanCon = 98,
            TongKgXuatThucTe = 10000m,
            HoSo = new HoSoTaiChinhInputModel
            {
                LoId = 2,
                TienGiong = 180_000_000m,
                DonGiaBanKg = 65_000m,
                TienBanHeo = 650_000_000m
            },
            ChiPhiItems =
            [
                new KhoanChiPhiItemViewModel { LoaiChiPhi = LoaiChiPhiConstants.Cam, SoLuongBao = 500m, KgMoiBao = 25m, DonGia = 340_000m, ThanhTien = 170_000_000m },
                new KhoanChiPhiItemViewModel { LoaiChiPhi = LoaiChiPhiConstants.Cam, SoLuongBao = 400m, KgMoiBao = 25m, DonGia = 350_000m, ThanhTien = 140_000_000m },
                new KhoanChiPhiItemViewModel { LoaiChiPhi = LoaiChiPhiConstants.ChuaBenh, ThanhTien = 12_000_000m },
                new KhoanChiPhiItemViewModel { LoaiChiPhi = LoaiChiPhiConstants.NhanCong, ThanhTien = 18_000_000m },
                new KhoanChiPhiItemViewModel { LoaiChiPhi = LoaiChiPhiConstants.Khac, ThanhTien = 10_000_000m }
            ]
        };
        if (!profitVm.HasFinancialData)
            throw new Exception("FAIL: Profit TaiChinhLoPageViewModel should have HasFinancialData = true");
        if (profitVm.TongSoBaoCam != 900m || profitVm.TongKgCamTheoBao != 22_500m || profitVm.TongTienCam != 310_000_000m)
            throw new Exception($"FAIL: Feed totals mismatch ({profitVm.TongSoBaoCam} bags, {profitVm.TongKgCamTheoBao} kg, {profitVm.TongTienCam} VND)");
        if (profitVm.TongChiPhi != 530_000_000m)
            throw new Exception($"FAIL: TongChiPhi expected 530000000, got {profitVm.TongChiPhi}");
        if (profitVm.LoiNhuan != 120_000_000m)
            throw new Exception($"FAIL: LoiNhuan expected 120000000, got {profitVm.LoiNhuan}");
        if (profitVm.GiaThanhMoiKg != 53_000m)
            throw new Exception($"FAIL: GiaThanhMoiKg expected 53000, got {profitVm.GiaThanhMoiKg}");
        if (profitVm.TySuatLoiNhuan != 22.6m)
            throw new Exception($"FAIL: TySuatLoiNhuan expected 22.6, got {profitVm.TySuatLoiNhuan}");
        Console.WriteLine("PASS: TaiChinhLo P&L, break-even cost/kg, and ROI calculation");

        // 3. Hằng số kiểm toán LichSuHanhDongConstants
        if (LichSuHanhDongConstants.CapNhatTaiChinhLo != "CAP_NHAT_TAI_CHINH_LO"
            || LichSuHanhDongConstants.ThemChiPhiLo != "THEM_CHI_PHI_LO"
            || LichSuHanhDongConstants.XoaChiPhiLo != "XOA_CHI_PHI_LO")
        {
            throw new Exception("FAIL: TaiChinhLo audit constants mismatch");
        }
        Console.WriteLine("PASS: TaiChinhLo audit action constants registered");

        // 4. Phân quyền CHUTRAI-only cho SaveHoSo, DownloadTemplate, ImportExcel
        foreach (var actionName in new[] { nameof(TaiChinhLoController.SaveHoSo), nameof(TaiChinhLoController.DownloadTemplate), nameof(TaiChinhLoController.ImportExcel) })
        {
            var method = typeof(TaiChinhLoController).GetMethod(actionName)
                ?? throw new Exception($"FAIL: Missing action {actionName} on TaiChinhLoController");
            var auth = method.GetCustomAttribute<AuthorizeAttribute>()
                ?? throw new Exception($"FAIL: {actionName} missing [Authorize] attribute");
            if (auth.Roles != AppRoles.ChuTrai)
                throw new Exception($"FAIL: {actionName} must be restricted to {AppRoles.ChuTrai}, got '{auth.Roles}'");
        }
        Console.WriteLine("PASS: TaiChinhLoController CHUTRAI-only authorization attributes");

        // 5. Excel template & parser round-trip
        var templateBytes = TaiChinhLoExcelService.BuildTemplate("LO-TEST-01", 1500m);
        if (templateBytes.Length < 1000)
            throw new Exception("FAIL: TaiChinhLo Excel template is unexpectedly small");
        using var ms = new MemoryStream(templateBytes);
        var parsed = TaiChinhLoExcelService.ParseWorkbook(ms);
        if (parsed.Errors.Count > 0)
            throw new Exception("FAIL: TaiChinhLo Excel template failed to parse: " + string.Join("; ", parsed.Errors));
        if (parsed.Expenses.Count != 5 || parsed.Revenue == null)
            throw new Exception($"FAIL: Expected 5 sample expenses + revenue row, got {parsed.Expenses.Count} expenses");
        Console.WriteLine("PASS: TaiChinhLo Excel template generation and parsing round-trip");

        // 6. Nhãn hiển thị & badge lịch sử cập nhật tài chính lô
        var auditCases = new[]
        {
            (LichSuHanhDongConstants.CapNhatTaiChinhLo, "Cập nhật thu & giống"),
            (LichSuHanhDongConstants.ThemChiPhiLo, "Thêm khoản chi"),
            (LichSuHanhDongConstants.XoaChiPhiLo, "Xóa khoản chi"),
            (LichSuHanhDongConstants.NhapExcel, "Nhập Excel")
        };
        foreach (var (action, expectedLabel) in auditCases)
        {
            var auditItem = new TaiChinhAuditItemViewModel { HanhDong = action };
            if (auditItem.HanhDongLabel != expectedLabel || string.IsNullOrWhiteSpace(auditItem.BadgeClass))
                throw new Exception($"FAIL: Audit label/badge mismatch for {action}");
        }
        Console.WriteLine("PASS: TaiChinhLo audit history viewmodel labels and badges");

        // 7. Tổng hợp tài chính toàn trại (Dashboard & TaiChinhLo Overview)
        var farmVm = new TaiChinhLoPageViewModel
        {
            AllBatchSummaries =
            [
                new TaiChinhBatchSummaryRowViewModel { LoId = 1, MaLo = "LO-01", DoanhThu = 500_000_000m, TienGiong = 150_000_000m, TienCam = 200_000_000m, TienChuaBenh = 10_000_000m },
                new TaiChinhBatchSummaryRowViewModel { LoId = 2, MaLo = "LO-02", DoanhThu = 100_000_000m, TienGiong = 80_000_000m, TienCam = 60_000_000m },
                new TaiChinhBatchSummaryRowViewModel { LoId = 3, MaLo = "LO-03" }
            ]
        };
        if (farmVm.FarmTongDoanhThu != 600_000_000m || farmVm.FarmTongChiPhi != 500_000_000m || farmVm.FarmLoiNhuan != 100_000_000m)
            throw new Exception("FAIL: Farm-wide revenue/cost/profit aggregation mismatch");
        if (farmVm.FarmSoLoCoDuLieu != 2 || farmVm.FarmSoLoLoi != 1 || farmVm.FarmSoLoLo != 1 || farmVm.FarmTySuatLoiNhuan != 20.0m)
            throw new Exception("FAIL: Farm-wide batch counts or ROI mismatch");

        var dashFin = new DashboardFinanceSummaryViewModel
        {
            TongSoLo = 3, SoLoCoDuLieu = 2, SoLoDangLoi = 1, SoLoDangLo = 1,
            TongDoanhThu = 600_000_000m, TongTienGiong = 230_000_000m, TongTienCam = 260_000_000m, TongTienChuaBenh = 10_000_000m
        };
        if (dashFin.TongChiPhi != 500_000_000m || dashFin.LoiNhuanRong != 100_000_000m || dashFin.TySuatLoiNhuan != 20.0m)
            throw new Exception("FAIL: DashboardFinanceSummaryViewModel calculation mismatch");
        Console.WriteLine("PASS: Farm-wide financial overview & Dashboard summary checks");

        // 8. AI Question Analyzer nhận diện chủ đề tài chính (không từ chối nhầm là ngoài phạm vi)
        var finIntent = AiQuestionAnalyzer.Analyze("Tổng doanh thu toàn trại và lợi nhuận các lô hiện tại là bao nhiêu?");
        if (!finIntent.Topics.HasFlag(AiTopic.Finance) || finIntent.IsClearlyOffTopic)
            throw new Exception("FAIL: AiQuestionAnalyzer should classify farm revenue/profit question as AiTopic.Finance");
        Console.WriteLine("PASS: AiQuestionAnalyzer recognizes AiTopic.Finance intent");

        // 9. Báo cáo tổng hợp: phát hiện ADG/FCR bất thường và liên kết tài chính lô
        var abnormalRow = new BaoCaoLoItemViewModel { MaLo = "TEST-A13", AdgGramNgay = 28900m, Fcr = 0.04m, DoanhThu = 0m, TongChiPhi = 12_000_000m };
        var normalRow = new BaoCaoLoItemViewModel { MaLo = "LO-OK", AdgGramNgay = 720m, Fcr = 2.45m, DoanhThu = 300_000_000m, TongChiPhi = 220_000_000m };
        if (!abnormalRow.IsAdgAbnormal || !abnormalRow.IsFcrAbnormal || !abnormalRow.IsMetricAbnormal)
            throw new Exception("FAIL: BaoCaoLoItemViewModel should flag abnormal ADG (28900) and FCR (0.04)");
        if (normalRow.IsMetricAbnormal)
            throw new Exception("FAIL: BaoCaoLoItemViewModel should not flag healthy ADG (720) and FCR (2.45)");
        var reportVm = new BaoCaoTongHopViewModel
        {
            TongDoanhThu = 300_000_000m,
            TongChiPhi = 232_000_000m,
            Items = [abnormalRow, normalRow]
        };
        if (reportVm.TongLoiNhuan != 68_000_000m || reportVm.SoLoChiSoBatThuong != 1)
            throw new Exception("FAIL: BaoCaoTongHopViewModel financial total or abnormal count mismatch");
        Console.WriteLine("PASS: BaoCao abnormal ADG/FCR detection & financial summary check");

        Console.WriteLine("All TaiChinhLo checks passed.");
    }
}
