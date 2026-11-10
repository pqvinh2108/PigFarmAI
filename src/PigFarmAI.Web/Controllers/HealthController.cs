using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Data;

namespace PigFarmAI.Web.Controllers;

public class HealthController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;

    public HealthController(ApplicationDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    [HttpGet("/Health/Database")]
    public async Task<IActionResult> Database()
    {
        // Trang chỉ hoạt động trong môi trường Development
        if (!_env.IsDevelopment())
        {
            return NotFound();
        }

        bool isConnected = false;
        string statusMessage;

        try
        {
            isConnected = await _context.Database.CanConnectAsync();
            statusMessage = isConnected 
                ? "Kết nối cơ sở dữ liệu thành công." 
                : "Không thể kết nối tới cơ sở dữ liệu.";
        }
        catch
        {
            isConnected = false;
            statusMessage = "Đã xảy ra lỗi khi cố gắng kết nối tới cơ sở dữ liệu.";
        }

        ViewBag.IsConnected = isConnected;
        ViewBag.StatusMessage = statusMessage;
        ViewBag.Provider = _context.Database.ProviderName ?? "Unknown";
        ViewBag.CheckedAt = DateTime.Now;

        return View();
    }
}

