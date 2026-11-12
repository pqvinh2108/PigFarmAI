using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

[Authorize(Roles = AppRoles.ChuTrai + "," + AppRoles.QuanLy + "," + AppRoles.NhanVien)]
public class TroLyAIController(IOpenAiChatService chat, ILivestockAuthorizationService authService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (await authService.IsAdminRestrictedAsync(User)) return View("AccessDeniedLivestock");
        ViewBag.IsConfigured = chat.IsConfigured;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("ai-chat")]
    [RequestSizeLimit(24576)]
    public async Task<IActionResult> Ask([FromBody] AiQuestion? question, CancellationToken cancellationToken)
    {
        if (await authService.IsAdminRestrictedAsync(User)) return Forbid();
        if (question == null || !ModelState.IsValid || string.IsNullOrWhiteSpace(question.Message))
            return BadRequest(new { error = "Vui lòng nhập câu hỏi từ 1 đến 2000 ký tự." });
        var history = question.History ?? [];
        if (history.Count > 6 || history.Any(t => t == null || (t.Role != "user" && t.Role != "assistant") ||
            string.IsNullOrWhiteSpace(t.Content) || t.Content.Length > 6000) || history.Sum(t => t.Content.Length) > 12000)
            return BadRequest(new { error = "Lịch sử trò chuyện quá dài hoặc không hợp lệ. Hãy bắt đầu cuộc trò chuyện mới." });
        var result = await chat.AskAsync(question.Message.Trim(), history, cancellationToken);
        return StatusCode(result.StatusCode, new { answer = result.Answer, error = result.Error });
    }
}

public sealed class AiQuestion
{
    [Required, StringLength(2000, MinimumLength = 1)]
    public string Message { get; set; } = "";
    public List<AiTurn>? History { get; set; }
}
