using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class PlaceholderController : Controller
{
    private readonly ILivestockAuthorizationService _authService;

    public PlaceholderController(ILivestockAuthorizationService authService)
    {
        _authService = authService;
    }

    // 7. Cân mẫu và kiểm đếm
    public async Task<IActionResult> CanMauKiemDem()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        return RedirectToAction("Index", "PhieuNghiepVu", new { loaiPhieu = LoaiPhieuConstants.CanMau });
    }

    // 8. Xuất bán
    public async Task<IActionResult> XuatBan()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        return RedirectToAction("Index", "PhieuNghiepVu", new { loaiPhieu = LoaiPhieuConstants.XuatBan });
    }

    // 9. Điều chỉnh dữ liệu
    public async Task<IActionResult> DieuChinh()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        return RedirectToAction("Index", "PhieuNghiepVu", new { loaiPhieu = LoaiPhieuConstants.DieuChinh });
    }

    // 10. Khóa kỳ
    public async Task<IActionResult> KhoaKy()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        return RedirectToAction("Index", "NhatKyNgay");
    }

    // 11. Báo cáo – thống kê
    public async Task<IActionResult> BaoCao()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        return RedirectToAction("Index", "BaoCao");
    }

    // 12. Nhập Excel
    public async Task<IActionResult> NhapExcel()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        return RedirectToAction("NhapExcel", "LoNuoi");
    }

    // 13. Trợ lý AI
    public async Task<IActionResult> TroLyAI()
    {
        if (await _authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        return RedirectToAction("Index", "TroLyAI");
    }
}

