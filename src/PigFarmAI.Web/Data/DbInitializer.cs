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

        // 1. Seed các vai trò nếu chưa tồn tại (chạy lại không tạo trùng)
        foreach (var role in AppRoles.AllRoles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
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
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(newUser, u.Role);
                    }
                }
                else
                {
                    // Đảm bảo user có đúng vai trò
                    if (!await userManager.IsInRoleAsync(existingUser, u.Role))
                    {
                        await userManager.AddToRoleAsync(existingUser, u.Role);
                    }
                }
            }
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
                    SucChua = 120,
                    DangHoatDong = true
                }
            );
            await context.SaveChangesAsync();
        }
    }
}
