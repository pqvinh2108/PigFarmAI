using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;
using PigFarmAI.Web.Models.ViewModels;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Services;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace PigFarmAI.Web.Controllers;

public class AdminController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ApplicationDbContext _context;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IOpenAiChatService _chatService;
    private readonly OpenAiOptions _openAiOptions;

    public AdminController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager,
        ApplicationDbContext context, SignInManager<ApplicationUser> signInManager,
        IOpenAiChatService chatService, IOptions<OpenAiOptions> openAiOptions)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _signInManager = signInManager;
        _chatService = chatService;
        _openAiOptions = openAiOptions.Value;
    }

    // GET: Admin/Index
    // Dashboard Quản trị & Giám sát hệ thống cho ADMIN
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Index()
    {
        var users = await _userManager.Users.ToListAsync();
        var recentFrom = DateTime.UtcNow.AddHours(7).Date.AddDays(-29).AddHours(-7);
        var loginSummary = await _context.LoginAuditEvents.AsNoTracking()
            .Where(e => e.OccurredUtc >= recentFrom)
            .GroupBy(_ => 1).Select(g => new
            {
                Success = g.Count(e => e.Succeeded),
                Failed = g.Count(e => !e.Succeeded && e.Result != "TWO_FACTOR")
            }).SingleOrDefaultAsync();
        var aiSummary = await _context.AiUsageEvents.AsNoTracking()
            .Where(e => e.OccurredUtc >= recentFrom)
            .GroupBy(_ => 1).Select(g => new
            {
                Count = g.Count(),
                Tokens = g.Sum(e => (long?)e.TotalTokens) ?? 0,
                Reported = g.Count(e => e.TotalTokens.HasValue)
            }).SingleOrDefaultAsync();
        var model = new AdminDashboardViewModel
        {
            TongSoUsers = users.Count,
            SoBiKhoa = users.Count(u => !u.DangHoatDong),
            OpenAiConfigured = _chatService.IsConfigured,
            OpenAiModel = _openAiOptions.Model,
            SuccessfulLogins = loginSummary?.Success ?? 0,
            FailedLogins = loginSummary?.Failed ?? 0,
            AiRequests = aiSummary?.Count ?? 0,
            AiTokens = aiSummary is { Reported: > 0 } ? aiSummary.Tokens : null,
            TongSoChuong = await _context.Chuongs.CountAsync(),
            TongSoLo = await _context.LoNuois.CountAsync()
        };

        // Tối ưu N+1: Lấy trước toàn bộ vai trò người dùng trong 1 truy vấn
        var userRolesLookup = await (from ur in _context.UserRoles
                                     join r in _context.Roles on ur.RoleId equals r.Id
                                     select new { ur.UserId, RoleName = r.Name })
                                     .ToListAsync();
        var roleByUserId = userRolesLookup.GroupBy(x => x.UserId)
                                          .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName).FirstOrDefault());

        foreach (var u in users)
        {
            var r = roleByUserId.GetValueOrDefault(u.Id);
            switch (r)
            {
                case AppRoles.Admin: model.SoAdmin++; break;
                case AppRoles.ChuTrai: model.SoChuTrai++; break;
                case AppRoles.QuanLy: model.SoQuanLy++; break;
                case AppRoles.NhanVien: model.SoNhanVien++; break;
                default: model.SoChuaPhanQuyen++; break;
            }
        }

        // Lấy 8 nhật ký hoạt động quản trị gần nhất
        var auditLogs = await _context.LichSuXuLys.AsNoTracking()
            .Include(l => l.NguoiDung)
            .Where(l => l.PhieuId == null)
            .OrderByDescending(l => l.ThoiDiem)
            .Take(8)
            .ToListAsync();

        model.RecentAuditLogs = auditLogs.Select(l => new AdminAuditLogItemViewModel
        {
            ThoiGian = l.ThoiDiem,
            NguoiThucHien = l.NguoiDung?.HoTen ?? l.NguoiDung?.UserName ?? "Hệ thống",
            HanhDong = l.HanhDong,
            NoiDung = l.NoiDung ?? ""
        }).ToList();

        return View(model);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Activity(string? kind, string? userId, DateOnly? from, DateOnly? to,
        string? result, int page = 1, CancellationToken cancellationToken = default)
    {
        const int pageSize = 50;
        var isAi = string.Equals(kind, "ai", StringComparison.OrdinalIgnoreCase);
        var localToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        from ??= localToday.AddDays(-29);
        to ??= localToday;
        if (from > to || from.Value.Year < 2)
            ModelState.AddModelError("", "Khoảng ngày không hợp lệ.");

        var accounts = await _context.Users.AsNoTracking().OrderBy(u => u.UserName)
            .Select(u => new SelectListItem(u.UserName ?? u.Id, u.Id)).ToListAsync(cancellationToken);
        if (!ModelState.IsValid)
            return View(new AdminActivityViewModel
            {
                IsAi = isAi, UserId = userId, From = from, To = to, Result = result, Accounts = accounts
            });

        var startUtc = from.Value.ToDateTime(TimeOnly.MinValue).AddHours(-7);
        var endUtc = to.Value.ToDateTime(TimeOnly.MaxValue).AddHours(-7);
        IQueryable<AdminActivityRow> rows;
        int succeeded, failed, pending = 0, count, reportedUsage = 0;
        long input = 0, output = 0, total = 0;
        if (isAi)
        {
            var events = _context.AiUsageEvents.AsNoTracking()
                .Where(e => e.OccurredUtc >= startUtc && e.OccurredUtc <= endUtc);
            if (!string.IsNullOrEmpty(userId)) events = events.Where(e => e.UserId == userId);
            if (result == "success") events = events.Where(e => e.StatusCode >= 200 && e.StatusCode < 300);
            if (result == "failed") events = events.Where(e => e.StatusCode < 200 || e.StatusCode >= 300);
            var stats = await events.GroupBy(_ => 1).Select(g => new
            {
                Count = g.Count(),
                Failed = g.Count(e => e.StatusCode < 200 || e.StatusCode >= 300),
                Input = g.Sum(e => (long?)e.InputTokens) ?? 0,
                Output = g.Sum(e => (long?)e.OutputTokens) ?? 0,
                Total = g.Sum(e => (long?)e.TotalTokens) ?? 0,
                Reported = g.Count(e => e.TotalTokens != null)
            }).SingleOrDefaultAsync(cancellationToken);
            count = stats?.Count ?? 0;
            failed = stats?.Failed ?? 0;
            succeeded = count - failed;
            input = stats?.Input ?? 0;
            output = stats?.Output ?? 0;
            total = stats?.Total ?? 0;
            reportedUsage = stats?.Reported ?? 0;
            rows = from e in events
                   join u in _context.Users.AsNoTracking() on e.UserId equals u.Id into accountsById
                   from u in accountsById.DefaultIfEmpty()
                   orderby e.OccurredUtc descending, e.Id descending
                   select new AdminActivityRow(e.OccurredUtc, e.UserId, u == null ? null : u.UserName,
                       e.StatusCode >= 200 && e.StatusCode < 300 ? "SUCCESS" : "FAILED",
                       null, null, null, e.Model, e.InputTokens, e.OutputTokens, e.TotalTokens);
        }
        else
        {
            var events = _context.LoginAuditEvents.AsNoTracking()
                .Where(e => e.OccurredUtc >= startUtc && e.OccurredUtc <= endUtc);
            if (!string.IsNullOrEmpty(userId)) events = events.Where(e => e.UserId == userId);
            if (result == "success") events = events.Where(e => e.Succeeded);
            if (result == "failed") events = events.Where(e => !e.Succeeded && e.Result != "TWO_FACTOR");
            if (result == "pending") events = events.Where(e => e.Result == "TWO_FACTOR");
            var stats = await events.GroupBy(_ => 1).Select(g => new
            {
                Count = g.Count(),
                Success = g.Count(e => e.Succeeded),
                Pending = g.Count(e => e.Result == "TWO_FACTOR")
            }).SingleOrDefaultAsync(cancellationToken);
            count = stats?.Count ?? 0;
            succeeded = stats?.Success ?? 0;
            pending = stats?.Pending ?? 0;
            failed = count - succeeded - pending;
            rows = from e in events
                   join u in _context.Users.AsNoTracking() on e.UserId equals u.Id into accountsById
                   from u in accountsById.DefaultIfEmpty()
                   orderby e.OccurredUtc descending, e.Id descending
                   select new AdminActivityRow(e.OccurredUtc, e.UserId, u == null ? null : u.UserName,
                       e.Result, e.Device, e.Browser, e.OperatingSystem, null, null, null, null);
        }

        var pageCount = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = Math.Clamp(page, 1, pageCount);
        return View(new AdminActivityViewModel
        {
            IsAi = isAi, UserId = userId, From = from, To = to, Result = result, Page = page,
            PageCount = pageCount, Count = count, Succeeded = succeeded, Failed = failed, Pending = pending,
            InputTokens = input, OutputTokens = output, TotalTokens = total, ReportedUsage = reportedUsage,
            Accounts = accounts, Rows = await rows.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken)
        });
    }

    // GET: Admin/FirstTimeSetup
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> FirstTimeSetup()
    {
        var adminUsers = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
        if (adminUsers.Count > 0)
        {
            TempData["ErrorMessage"] = "Hệ thống đã có quản trị viên. Chức năng khởi tạo ban đầu đã bị khóa.";
            return RedirectToAction("Index", "Home");
        }

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Challenge();
        if (!currentUser.DangHoatDong) return Forbid();
        return View(currentUser);
    }

    // POST: Admin/ClaimFirstAdmin
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClaimFirstAdmin()
    {
        await using var transaction = await BeginAdminTransactionAsync();
        var adminUsers = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
        if (adminUsers.Count > 0)
        {
            TempData["ErrorMessage"] = "Hệ thống đã có quản trị viên. Thao tác bị từ chối.";
            return RedirectToAction("Index", "Home");
        }

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Challenge();
        if (!currentUser.DangHoatDong) return Forbid();

        if (!await _roleManager.RoleExistsAsync(AppRoles.Admin))
        {
            var roleResult = await _roleManager.CreateAsync(new IdentityRole(AppRoles.Admin));
            if (!roleResult.Succeeded)
            {
                SetIdentityError(roleResult);
                return RedirectToAction(nameof(FirstTimeSetup));
            }
        }

        var oldRoles = await _userManager.GetRolesAsync(currentUser);
        if (oldRoles.Count > 0)
        {
            var removal = await _userManager.RemoveFromRolesAsync(currentUser, oldRoles);
            if (!removal.Succeeded)
            {
                SetIdentityError(removal);
                return RedirectToAction(nameof(FirstTimeSetup));
            }
        }
        var result = await _userManager.AddToRoleAsync(currentUser, AppRoles.Admin);
        if (result.Succeeded)
        {
            // Ghi nhật ký khởi tạo
            _context.LichSuXuLys.Add(new LichSuXuLy
            {
                NguoiDungId = currentUser.Id,
                ThoiDiem = DateTime.Now,
                HanhDong = "KHOI_TAO_ADMIN",
                NoiDung = $"Khởi tạo tài khoản Quản trị viên (ADMIN) đầu tiên: {currentUser.UserName}"
            });
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
            await _signInManager.RefreshSignInAsync(currentUser);
            TempData["SuccessMessage"] = $"Tài khoản {currentUser.UserName} đã được cấp vai trò Quản trị viên (ADMIN) thành công!";
            return RedirectToAction(nameof(Index));
        }

        TempData["ErrorMessage"] = "Có lỗi xảy ra khi gán vai trò: " + string.Join(", ", result.Errors.Select(e => e.Description));
        return RedirectToAction(nameof(FirstTimeSetup));
    }

    // GET: Admin/Users
    // Quản lý danh sách tài khoản, tìm kiếm & bộ lọc vai trò
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Users(string? roleFilter)
    {
        var users = await _userManager.Users.OrderBy(u => u.UserName).ToListAsync();
        var viewModels = new List<UserRoleViewModel>();

        string filter = (roleFilter ?? "ALL").Trim().ToUpperInvariant();

        // Tối ưu N+1: Lấy trước toàn bộ vai trò người dùng trong 1 truy vấn
        var userRolesLookup = await (from ur in _context.UserRoles
                                     join r in _context.Roles on ur.RoleId equals r.Id
                                     select new { ur.UserId, RoleName = r.Name })
                                     .ToListAsync();
        var rolesByUserId = userRolesLookup.GroupBy(x => x.UserId)
                                           .ToDictionary(g => g.Key, g => g.Select(x => x.RoleName ?? "").ToList());
        var lastLogins = await _context.LoginAuditEvents.AsNoTracking()
            .Where(e => e.UserId != null && e.Succeeded)
            .GroupBy(e => e.UserId!)
            .Select(g => new { UserId = g.Key, LastLoginUtc = g.Max(e => e.OccurredUtc) })
            .ToDictionaryAsync(e => e.UserId, e => e.LastLoginUtc);

        foreach (var u in users)
        {
            var roles = rolesByUserId.GetValueOrDefault(u.Id, []);
            string primaryRole = roles.FirstOrDefault() ?? "";

            bool match = filter switch
            {
                "PENDING" => roles.Count == 0,
                "LOCKED" => !u.DangHoatDong,
                "ADMIN" => primaryRole == AppRoles.Admin,
                "CHUTRAI" => primaryRole == AppRoles.ChuTrai,
                "QUANLY" => primaryRole == AppRoles.QuanLy,
                "NHANVIEN" => primaryRole == AppRoles.NhanVien,
                _ => true
            };

            if (match)
            {
                viewModels.Add(new UserRoleViewModel
                {
                    UserId = u.Id,
                    UserName = u.UserName ?? string.Empty,
                    Email = u.Email ?? string.Empty,
                    HoTen = u.HoTen,
                    DangHoatDong = u.DangHoatDong,
                    LastLoginUtc = lastLogins.TryGetValue(u.Id, out var lastLogin) ? lastLogin : null,
                    Roles = roles,
                    SelectedRole = primaryRole
                });
            }
        }

        ViewBag.RoleFilter = filter;
        ViewBag.AvailableRoles = AppRoles.AllRoles;
        return View(viewModels);
    }

    // POST: Admin/CreateUser
    // Tạo tài khoản mới trực tiếp từ giao diện Admin
    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(AdminCreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Thông tin tạo tài khoản không hợp lệ. Vui lòng kiểm tra lại.";
            return RedirectToAction(nameof(Users));
        }

        if (!AppRoles.AllRoles.Contains(model.Role))
        {
            TempData["ErrorMessage"] = "Vai trò được chọn không hợp lệ.";
            return RedirectToAction(nameof(Users));
        }

        // Kiểm tra trùng username hoặc email
        if (await _userManager.FindByNameAsync(model.UserName) != null)
        {
            TempData["ErrorMessage"] = $"Tên đăng nhập '{model.UserName}' đã tồn tại.";
            return RedirectToAction(nameof(Users));
        }

        if (await _userManager.FindByEmailAsync(model.Email) != null)
        {
            TempData["ErrorMessage"] = $"Địa chỉ email '{model.Email}' đã được sử dụng.";
            return RedirectToAction(nameof(Users));
        }

        await using var transaction = await BeginAdminTransactionAsync();

        var newUser = new ApplicationUser
        {
            UserName = model.UserName.Trim(),
            Email = model.Email.Trim(),
            HoTen = model.HoTen.Trim(),
            DangHoatDong = true,
            EmailConfirmed = true
        };

        var createResult = await _userManager.CreateAsync(newUser, model.Password);
        if (!createResult.Succeeded)
        {
            SetIdentityError(createResult);
            return RedirectToAction(nameof(Users));
        }

        var roleResult = await _userManager.AddToRoleAsync(newUser, model.Role);
        if (!roleResult.Succeeded)
        {
            SetIdentityError(roleResult);
            return RedirectToAction(nameof(Users));
        }

        // Ghi nhật ký kiểm toán
        var currentAdminId = _userManager.GetUserId(User) ?? "";
        _context.LichSuXuLys.Add(new LichSuXuLy
        {
            NguoiDungId = currentAdminId,
            ThoiDiem = DateTime.Now,
            HanhDong = "TAO_TAI_KHOAN",
            NoiDung = $"Tạo tài khoản mới '{newUser.UserName}' ({newUser.HoTen}) với vai trò '{model.Role}'"
        });
        await _context.SaveChangesAsync();

        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Đã tạo thành công tài khoản '{newUser.UserName}' với vai trò '{model.Role}'.";
        return RedirectToAction(nameof(Users));
    }

    // POST: Admin/ResetPassword
    // Đặt lại mật khẩu mới cho người dùng
    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(AdminResetPasswordViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.UserId) || string.IsNullOrWhiteSpace(model.NewPassword) || model.NewPassword.Length < 6)
        {
            TempData["ErrorMessage"] = "Mật khẩu mới phải có tối thiểu 6 ký tự.";
            return RedirectToAction(nameof(Users));
        }

        var targetUser = await _userManager.FindByIdAsync(model.UserId);
        if (targetUser == null) return NotFound();

        await using var transaction = await BeginAdminTransactionAsync();

        var token = await _userManager.GeneratePasswordResetTokenAsync(targetUser);
        var result = await _userManager.ResetPasswordAsync(targetUser, token, model.NewPassword);

        if (result.Succeeded)
        {
            await _userManager.UpdateSecurityStampAsync(targetUser);

            // Ghi nhật ký kiểm toán
            var currentAdminId = _userManager.GetUserId(User) ?? "";
            _context.LichSuXuLys.Add(new LichSuXuLy
            {
                NguoiDungId = currentAdminId,
                ThoiDiem = DateTime.Now,
                HanhDong = "DAT_LAI_MAT_KHAU",
                NoiDung = $"Đặt lại mật khẩu cho tài khoản '{targetUser.UserName}'"
            });
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Đã đặt lại mật khẩu mới cho tài khoản '{targetUser.UserName}' thành công.";
        }
        else
        {
            SetIdentityError(result);
        }

        return RedirectToAction(nameof(Users));
    }

    // POST: Admin/AssignRole
    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignRole(string userId, string roleName)
    {
        if (string.IsNullOrWhiteSpace(userId)) return BadRequest();
        await using var transaction = await BeginAdminTransactionAsync();
        var targetUser = await _userManager.FindByIdAsync(userId);
        if (targetUser == null) return NotFound();

        if (!AppRoles.AllRoles.Contains(roleName))
        {
            TempData["ErrorMessage"] = "Vai trò không hợp lệ.";
            return RedirectToAction(nameof(Users));
        }

        if (!await _roleManager.RoleExistsAsync(roleName))
        {
            TempData["ErrorMessage"] = "Vai trò chưa được khởi tạo trong hệ thống.";
            return RedirectToAction(nameof(Users));
        }

        var currentRoles = await _userManager.GetRolesAsync(targetUser);
        string oldRole = currentRoles.FirstOrDefault() ?? "Chưa gán";

        if (currentRoles.Contains(AppRoles.Admin) && roleName != AppRoles.Admin)
        {
            var activeAdmins = (await _userManager.GetUsersInRoleAsync(AppRoles.Admin)).Count(u => u.DangHoatDong);
            if (activeAdmins <= 1 && targetUser.DangHoatDong)
            {
                TempData["ErrorMessage"] = "Phải giữ lại ít nhất một quản trị viên đang hoạt động.";
                return RedirectToAction(nameof(Users));
            }
        }

        if (currentRoles.Count > 0)
        {
            var removal = await _userManager.RemoveFromRolesAsync(targetUser, currentRoles);
            if (!removal.Succeeded)
            {
                SetIdentityError(removal);
                return RedirectToAction(nameof(Users));
            }
        }

        var result = await _userManager.AddToRoleAsync(targetUser, roleName);
        if (result.Succeeded)
        {
            var canceledSchedules = roleName == AppRoles.Admin
                ? await CloseAssignmentsAsync(targetUser.Id, "đổi vai trò sang ADMIN")
                : 0;

            // Ghi nhật ký kiểm toán
            var currentAdminId = _userManager.GetUserId(User) ?? "";
            _context.LichSuXuLys.Add(new LichSuXuLy
            {
                NguoiDungId = currentAdminId,
                ThoiDiem = DateTime.Now,
                HanhDong = "DOI_VAI_TRO",
                NoiDung = $"Đổi vai trò tài khoản '{targetUser.UserName}' từ '{oldRole}' sang '{roleName}'. Hủy {canceledSchedules} lịch chưa bắt đầu."
            });
            await _context.SaveChangesAsync();

            await _userManager.UpdateSecurityStampAsync(targetUser);
            await transaction.CommitAsync();
            if (targetUser.Id == _userManager.GetUserId(User))
                await _signInManager.RefreshSignInAsync(targetUser);
            TempData["SuccessMessage"] = $"Đã cập nhật vai trò của tài khoản {targetUser.UserName} thành '{roleName}'.";
            if (targetUser.Id == _userManager.GetUserId(User) && roleName != AppRoles.Admin)
                return RedirectToAction("Index", "Home");
        }
        else
        {
            TempData["ErrorMessage"] = "Lỗi khi gán vai trò: " + string.Join(", ", result.Errors.Select(e => e.Description));
        }

        return RedirectToAction(nameof(Users));
    }

    // POST: Admin/ToggleUserStatus
    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserStatus(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId)) return BadRequest();
        await using var transaction = await BeginAdminTransactionAsync();
        var targetUser = await _userManager.FindByIdAsync(userId);
        if (targetUser == null) return NotFound();

        if (targetUser.Id == _userManager.GetUserId(User))
        {
            TempData["ErrorMessage"] = "Không thể tự khóa tài khoản đang sử dụng.";
            return RedirectToAction(nameof(Users));
        }
        if (targetUser.DangHoatDong && await _userManager.IsInRoleAsync(targetUser, AppRoles.Admin)
            && (await _userManager.GetUsersInRoleAsync(AppRoles.Admin)).Count(u => u.DangHoatDong) <= 1)
        {
            TempData["ErrorMessage"] = "Phải giữ lại ít nhất một quản trị viên đang hoạt động.";
            return RedirectToAction(nameof(Users));
        }
        targetUser.DangHoatDong = !targetUser.DangHoatDong;

        var canceledSchedules = !targetUser.DangHoatDong
            ? await CloseAssignmentsAsync(targetUser.Id, "tài khoản bị tạm khóa")
            : 0;

        var result = await _userManager.UpdateSecurityStampAsync(targetUser);
        if (!result.Succeeded)
        {
            SetIdentityError(result);
            return RedirectToAction(nameof(Users));
        }

        // Ghi nhật ký kiểm toán
        var currentAdminId = _userManager.GetUserId(User) ?? "";
        _context.LichSuXuLys.Add(new LichSuXuLy
        {
            NguoiDungId = currentAdminId,
            ThoiDiem = DateTime.Now,
            HanhDong = targetUser.DangHoatDong ? "MO_KHOA_TAI_KHOAN" : "KHOA_TAI_KHOAN",
            NoiDung = targetUser.DangHoatDong 
                ? $"Mở khóa tài khoản '{targetUser.UserName}'" 
                : $"Tạm khóa tài khoản '{targetUser.UserName}'. Hủy {canceledSchedules} lịch chưa bắt đầu."
        });
        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        TempData["SuccessMessage"] = targetUser.DangHoatDong 
            ? $"Đã mở khóa tài khoản {targetUser.UserName}." 
            : $"Đã tạm khóa tài khoản {targetUser.UserName}.";

        return RedirectToAction(nameof(Users));
    }

    private async Task<int> CloseAssignmentsAsync(string userId, string reason)
    {
        var now = DateTime.Now;
        var assignments = await _context.PhanCongs
            .Where(p => p.NguoiDungId == userId && (p.DenLuc == null || p.DenLuc > now))
            .ToListAsync();
        var scheduled = assignments.Where(p => p.TuLuc >= now).ToList();
        _context.PhanCongs.RemoveRange(scheduled);

        foreach (var assignment in assignments.Where(p => p.TuLuc < now))
        {
            assignment.DenLuc = now;
            var note = $"{assignment.GhiChu} [Tự động đóng do {reason}]";
            assignment.GhiChu = note.Length <= 500 ? note : note[..500];
        }

        return scheduled.Count;
    }

    private void SetIdentityError(IdentityResult result) =>
        TempData["ErrorMessage"] = "Không thể lưu thay đổi: " + string.Join(", ", result.Errors.Select(e => e.Description));

    private async Task<IDbContextTransaction> BeginAdminTransactionAsync()
    {
        var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Database.ExecuteSqlRawAsync("""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource = N'PigFarmAI.AdminManagement',
                    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 50001, N'Không thể khóa thao tác quản trị. Vui lòng thử lại.', 1;
                """);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }
}
