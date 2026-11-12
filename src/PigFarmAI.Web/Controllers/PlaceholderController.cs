using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PigFarmAI.Web.Controllers;

[Authorize]
public class PlaceholderController : Controller
{
    // 7. Cân mẫu và kiểm đếm
    public IActionResult CanMauKiemDem()
    {
        ViewData["Title"] = "Cân mẫu và kiểm đếm heo";
        return View();
    }

    // 8. Xuất bán
    public IActionResult XuatBan()
    {
        return RedirectToAction("Index", "PhieuNghiepVu", new { loaiPhieu = "XUAT_BAN" });
    }

    // 9. Điều chỉnh dữ liệu
    public IActionResult DieuChinh()
    {
        ViewData["Title"] = "Điều chỉnh dữ liệu kiểm kê";
        return View();
    }

    // 10. Khóa kỳ
    public IActionResult KhoaKy()
    {
        ViewData["Title"] = "Khóa kỳ sổ sách chăn nuôi";
        return View();
    }

    // 11. Báo cáo – thống kê
    public IActionResult BaoCao()
    {
        return RedirectToAction("Index", "BaoCao");
    }

    // 12. Nhập Excel
    public IActionResult NhapExcel()
    {
        ViewData["Title"] = "Nhập dữ liệu từ Excel";
        return View();
    }

    // 13. Trợ lý AI
    public IActionResult TroLyAI()
    {
        return RedirectToAction("Index", "TroLyAI");
    }
}

