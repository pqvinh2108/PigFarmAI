using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PigFarmAI.Web.Models;
using PigFarmAI.Web.Models.Constants;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Data;

public static class DbInitializer
{
    public static async Task SeedRolesAndDefaultUsersAsync(IServiceProvider serviceProvider, IConfiguration configuration)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbInitializer));

        // 1. Seed các vai trò nếu chưa tồn tại (chạy lại không tạo trùng)
        foreach (var role in AppRoles.AllRoles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)), $"tạo vai trò {role}");
            }
        }

        // 2. Mật khẩu tài khoản khởi tạo lấy từ User Secrets (không hardcode hoặc ghi vào Git)
        var defaultPassword = configuration["SeedData:DefaultPassword"];
        if (!string.IsNullOrWhiteSpace(defaultPassword))
        {
            var seedUsers = new[]
            {
                new { Email = "admin@pigfarm.vn", HoTen = "Quản trị viên Hệ thống", Role = AppRoles.Admin },
                new { Email = "chutrai@pigfarm.vn", HoTen = "Chủ trại Nguyễn Văn An", Role = AppRoles.ChuTrai },
                new { Email = "quanly@pigfarm.vn", HoTen = "Quản lý Trần Quang Vinh", Role = AppRoles.QuanLy },
                new { Email = "nhanvien@pigfarm.vn", HoTen = "Nhân viên Lê Văn Chăm", Role = AppRoles.NhanVien }
            };

            foreach (var u in seedUsers)
            {
                var existingUser = await userManager.FindByEmailAsync(u.Email);
                if (existingUser == null)
                {
                    var newUser = new ApplicationUser
                    {
                        UserName = u.Email,
                        Email = u.Email,
                        HoTen = u.HoTen,
                        EmailConfirmed = true,
                        DangHoatDong = true
                    };

                    var result = await userManager.CreateAsync(newUser, defaultPassword);
                    EnsureSucceeded(result, $"tạo tài khoản {u.Email}");
                    EnsureSucceeded(await userManager.AddToRoleAsync(newUser, u.Role), $"gán vai trò cho {u.Email}");
                    logger.LogInformation("Đã tạo tài khoản mẫu {Email} với vai trò {Role}.", u.Email, u.Role);
                }
                // Tài khoản đã có: giữ nguyên quyền do admin quản lý, không gán lại khi khởi động.
            }
        }
        else
        {
            logger.LogWarning("Chưa cấu hình SeedData:DefaultPassword; bỏ qua tạo tài khoản mẫu. Đặt mật khẩu trong User Secrets rồi khởi động lại web.");
        }

        // 3. Seed dữ liệu chuồng mẫu ban đầu nếu bảng Chuongs còn trống
        if (!await context.Chuongs.AnyAsync())
        {
            context.Chuongs.AddRange(
                new Chuong
                {
                    MaChuong = "CH-A1",
                    TenChuong = "Chuồng nuôi thịt dãy A1",
                    SucChua = 100,
                    DangHoatDong = true
                },
                new Chuong
                {
                    MaChuong = "CH-B1",
                    TenChuong = "Chuồng nuôi thịt dãy B1",
                    SucChua = 100,
                    DangHoatDong = true
                }
            );
            await context.SaveChangesAsync();
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"Không thể {operation}: " +
                string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}")));
    }
}
