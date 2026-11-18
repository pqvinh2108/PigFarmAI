-- Chỉ đọc; chạy sau khi đã áp dụng migrations.
USE [PigFarmAI];
GO
SELECT DB_NAME() AS DatabaseName, @@SERVERNAME AS ServerName;

SELECT [MigrationId], [ProductVersion]
FROM [dbo].[__EFMigrationsHistory]
ORDER BY [MigrationId];

SELECT s.name AS SchemaName, t.name AS TableName, SUM(p.rows) AS [RowCount]
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
GROUP BY s.name, t.name
ORDER BY s.name, t.name;

-- Không lấy PasswordHash, SecurityStamp hay token đăng nhập.
SELECT u.Id, u.UserName, u.HoTen, u.DangHoatDong, r.Name AS VaiTro
FROM dbo.AspNetUsers AS u
LEFT JOIN dbo.AspNetUserRoles AS ur ON ur.UserId = u.Id
LEFT JOIN dbo.AspNetRoles AS r ON r.Id = ur.RoleId
ORDER BY u.UserName;

SELECT TOP (100) * FROM dbo.Chuongs ORDER BY ChuongId;
SELECT TOP (100) * FROM dbo.LoNuois ORDER BY LoId DESC;
SELECT TOP (100) * FROM dbo.PhieuNghiepVus ORDER BY PhieuId DESC;
GO
