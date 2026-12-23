-- Chạy trong SSMS trên SQL Server phát triển.
-- Sau đó chọn PigFarmAI và chạy artifacts/sql/PigFarmAI.Migrations.sql.
USE [master];
GO
IF DB_ID(N'PigFarmAI') IS NULL
BEGIN
    CREATE DATABASE [PigFarmAI];
END;
GO
USE [PigFarmAI];
GO
SELECT DB_NAME() AS DatabaseName, @@SERVERNAME AS ServerName;
GO
