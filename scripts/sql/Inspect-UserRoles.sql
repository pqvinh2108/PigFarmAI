-- Xem quyền được lưu bởi ASP.NET Core Identity; không sửa mật khẩu bằng SQL.
USE [PigFarmAI];
GO
SELECT u.UserName, u.HoTen, u.DangHoatDong, r.Name AS VaiTro
FROM dbo.AspNetUsers AS u
LEFT JOIN dbo.AspNetUserRoles AS ur ON ur.UserId = u.Id
LEFT JOIN dbo.AspNetRoles AS r ON r.Id = ur.RoleId
ORDER BY u.UserName, r.Name;

SELECT Name AS VaiTroHeThong FROM dbo.AspNetRoles ORDER BY Name;
GO
