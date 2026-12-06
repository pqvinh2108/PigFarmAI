using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Services;

namespace PigFarmAI.Web.Controllers;

public partial class AdminController
{
    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditUser(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return NotFound();
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();
        return View(new AdminEditUserViewModel
        {
            UserId = user.Id, UserName = user.UserName ?? user.Id, HoTen = user.HoTen, Email = user.Email ?? "",
            PhoneNumber = user.PhoneNumber, ConcurrencyStamp = user.ConcurrencyStamp ?? ""
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditUser(AdminEditUserViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.UserId)) return BadRequest();
        await using var tx = await BeginAdminTransactionAsync();
        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user == null) return NotFound();
        model.UserName = user.UserName ?? user.Id;
        if (!ModelState.IsValid) return View(model);
        if (user.ConcurrencyStamp != model.ConcurrencyStamp)
        {
            TempData["ErrorMessage"] = "Tài khoản vừa thay đổi. Kiểm tra thông tin mới trước khi lưu lại.";
            return RedirectToAction(nameof(EditUser), new { userId = user.Id });
        }

        var email = model.Email.Trim();
        var phone = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        var name = model.HoTen.Trim();
        var emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
        var phoneChanged = user.PhoneNumber != phone;
        if (emailChanged)
        {
            if (_userManager.Options.SignIn.RequireConfirmedEmail || user.TwoFactorEnabled)
                ModelState.AddModelError(nameof(model.Email), "Tài khoản yêu cầu xác thực khi đăng nhập. Không thể đổi email từ màn hình này.");
            var existing = await _userManager.FindByEmailAsync(email);
            if (existing != null && existing.Id != user.Id)
                ModelState.AddModelError(nameof(model.Email), "Email đã được tài khoản khác sử dụng.");
        }
        if (phoneChanged && user.TwoFactorEnabled && user.PhoneNumberConfirmed)
            ModelState.AddModelError(nameof(model.PhoneNumber), "Số điện thoại đã được xác thực cho tài khoản dùng xác thực hai bước.");
        if (!ModelState.IsValid) return View(model);
        if (!emailChanged && !phoneChanged && user.HoTen == name)
            return RedirectToAction(nameof(Users));

        user.HoTen = name;
        IdentityResult result;
        if (emailChanged)
        {
            if (phoneChanged)
            {
                user.PhoneNumber = phone;
                user.PhoneNumberConfirmed = false;
            }
            result = await _userManager.SetEmailAsync(user, email);
        }
        else if (phoneChanged)
        {
            result = await _userManager.SetPhoneNumberAsync(user, phone);
        }
        else
        {
            result = await _userManager.UpdateAsync(user);
        }
        if (!result.Succeeded)
        {
            SetIdentityError(result);
            return RedirectToAction(nameof(EditUser), new { userId = user.Id });
        }

        AddManagementAudit("SUA_TAI_KHOAN", $"Cập nhật hồ sơ tài khoản '{model.UserName}' (ID {user.Id}).");
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
        if (user.Id == _userManager.GetUserId(User))
            await _signInManager.RefreshSignInAsync(user);
        TempData["SuccessMessage"] = emailChanged
            ? "Đã lưu hồ sơ. Tài khoản cần xác thực email mới."
            : "Đã lưu hồ sơ tài khoản.";
        return RedirectToAction(nameof(Users));
    }

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteUser(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return NotFound();
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();
        return View(new AdminDeleteUserViewModel(user.Id, user.UserName ?? user.Id, user.HoTen, await DeletionBlockAsync(user)));
    }

    [HttpPost, ActionName(nameof(DeleteUser)), ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteUserConfirmed(string? userId, bool confirm,
        [FromServices] AccountAvatarStore avatars, [FromServices] ILogger<AdminController> logger)
    {
        if (!confirm || string.IsNullOrWhiteSpace(userId)) return BadRequest();
        await using var tx = await BeginAdminTransactionAsync();
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();
        if (await DeletionBlockAsync(user) is { } reason)
        {
            Response.StatusCode = StatusCodes.Status409Conflict;
            return View(nameof(DeleteUser), new AdminDeleteUserViewModel(user.Id, user.UserName ?? user.Id, user.HoTen, reason));
        }

        try
        {
            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                SetIdentityError(result);
                return RedirectToAction(nameof(DeleteUser), new { userId });
            }
            AddManagementAudit("XOA_TAI_KHOAN", $"Xóa tài khoản '{user.UserName}' (ID {user.Id}).");
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            TempData["ErrorMessage"] = "Tài khoản vừa thay đổi hoặc có dữ liệu liên quan. Kiểm tra lại trước khi xóa.";
            return RedirectToAction(nameof(Users));
        }

        try { avatars.Remove(user.Id); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove avatar for deleted account {UserId}.", user.Id);
        }
        TempData["SuccessMessage"] = "Đã xóa tài khoản.";
        return RedirectToAction(nameof(Users));
    }

    private async Task<string?> DeletionBlockAsync(ApplicationUser user)
    {
        if (user.Id == _userManager.GetUserId(User)) return "Tài khoản đang đăng nhập cần được giữ lại.";
        if (user.DangHoatDong) return "Hãy khóa tài khoản trước khi xóa.";
        var id = user.Id;
        if (await _context.PhanCongs.AnyAsync(p => p.NguoiDungId == id)
            || await _context.PhieuNghiepVus.AnyAsync(p => p.NguoiLapId == id || p.NguoiXacNhanId == id)
            || await _context.NhatKyNgays.AnyAsync(n => n.NguoiChotId == id)
            || await _context.KyKhoas.AnyAsync(k => k.NguoiKhoaId == id)
            || await _context.KeHoachCams.AnyAsync(k => k.NguoiCapNhatId == id || k.NguoiPhanChiaId == id)
            || await _context.LichSuXuLys.AnyAsync(l => l.NguoiDungId == id)
            || await _context.LichSuHoiDapAIs.AnyAsync(h => h.NguoiDungId == id)
            || await _context.LoginAuditEvents.AnyAsync(e => e.UserId == id)
            || await _context.AiUsageEvents.AnyAsync(e => e.UserId == id))
            return "Tài khoản có dữ liệu nghiệp vụ hoặc lịch sử hoạt động. Có thể giữ tài khoản ở trạng thái khóa.";
        return null;
    }

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Settings()
    {
        var saved = await _context.CauHinhHeThongs.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == CauHinhHeThong.SingletonId);
        return View(new AdminSettingsViewModel
        {
            AiEnabled = saved?.BatTroLyAI ?? true,
            ModelOverride = saved?.MoHinhAI,
            Revision = saved?.PhienBan ?? Guid.Empty,
            DefaultModel = _openAiOptions.Model,
            DefaultGeminiModel = _geminiOptions.Model,
            ApiKeyConfigured = !string.IsNullOrWhiteSpace(_openAiOptions.ApiKey),
            GeminiKeyConfigured = !string.IsNullOrWhiteSpace(_geminiOptions.ApiKey)
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Settings(AdminSettingsViewModel model)
    {
        model.DefaultModel = _openAiOptions.Model;
        model.DefaultGeminiModel = _geminiOptions.Model;
        model.ApiKeyConfigured = !string.IsNullOrWhiteSpace(_openAiOptions.ApiKey);
        model.GeminiKeyConfigured = !string.IsNullOrWhiteSpace(_geminiOptions.ApiKey);
        if (model.ModelOverride?.StartsWith("sk-", StringComparison.OrdinalIgnoreCase) == true
            || model.ModelOverride?.StartsWith("AIza", StringComparison.OrdinalIgnoreCase) == true
            || model.ModelOverride?.StartsWith("AQ.", StringComparison.OrdinalIgnoreCase) == true)
        {
            model.ModelOverride = null;
            ModelState.Remove(nameof(model.ModelOverride));
            ModelState.AddModelError(nameof(model.ModelOverride), "Chỉ nhập tên mô hình tại đây (không dán khóa API).");
        }
        if (!ModelState.IsValid) return View(model);
        await using var tx = await BeginAdminTransactionAsync();
        var saved = await _context.CauHinhHeThongs.FindAsync(CauHinhHeThong.SingletonId);
        if ((saved?.PhienBan ?? Guid.Empty) != model.Revision)
        {
            TempData["ErrorMessage"] = "Cấu hình vừa được thay đổi. Kiểm tra lại trước khi lưu.";
            return RedirectToAction(nameof(Settings));
        }
        if (saved == null)
        {
            saved = new CauHinhHeThong();
            _context.CauHinhHeThongs.Add(saved);
        }
        var oldState = saved.BatTroLyAI ? "bật" : "tắt";
        var oldModel = saved.MoHinhAI ?? _openAiOptions.Model;
        saved.BatTroLyAI = model.AiEnabled;
        saved.MoHinhAI = string.IsNullOrWhiteSpace(model.ModelOverride) ? null : model.ModelOverride;
        saved.PhienBan = Guid.NewGuid();
        var newState = saved.BatTroLyAI ? "bật" : "tắt";
        AddManagementAudit("CAP_NHAT_CAU_HINH", $"Trợ lý AI từ {oldState} sang {newState}, mô hình từ '{oldModel}' sang '{saved.MoHinhAI ?? _openAiOptions.Model}'.");
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["SuccessMessage"] = "Đã lưu cấu hình hệ thống.";
        return RedirectToAction(nameof(Settings));
    }

    private void AddManagementAudit(string action, string description) => _context.LichSuXuLys.Add(new LichSuXuLy
    {
        NguoiDungId = _userManager.GetUserId(User)!,
        ThoiDiem = DateTime.Now, HanhDong = action, NoiDung = description
    });
}
