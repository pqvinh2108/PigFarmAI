-- Chỉ đọc: kiểm tra toàn bộ bảng, khóa chính (PK), khóa ngoại (FK), ràng buộc CHECK và UNIQUE index của PigFarmAI.
USE [PigFarmAI];
GO

-- 1. Danh sách bảng và số dòng hiện tại
SELECT t.name AS TenBang, SUM(p.rows) AS SoDong
FROM sys.tables AS t
JOIN sys.partitions AS p ON t.object_id = p.object_id AND p.index_id IN (0, 1)
WHERE t.is_ms_shipped = 0
GROUP BY t.name
ORDER BY t.name;

-- 2. Danh sách Khóa chính (PK)
SELECT t.name AS TenBang, kc.name AS TenKhoaChinh,
       STRING_AGG(c.name, ', ') WITHIN GROUP (ORDER BY ic.key_ordinal) AS CotKhoaChinh
FROM sys.key_constraints AS kc
JOIN sys.tables AS t ON kc.parent_object_id = t.object_id
JOIN sys.index_columns AS ic ON kc.parent_object_id = ic.object_id AND kc.unique_index_id = ic.index_id
JOIN sys.columns AS c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
WHERE kc.type = 'PK'
GROUP BY t.name, kc.name
ORDER BY t.name;

-- 3. Danh sách Khóa ngoại (FK) và hành vi xóa
SELECT pt.name AS BangCon,
       pc.name AS CotKhoaNgoai,
       rt.name AS BangCha,
       rc.name AS CotThamChieu,
       fk.delete_referential_action_desc AS HanhViXoa,
       fk.name AS TenRangBuoc
FROM sys.foreign_keys AS fk
JOIN sys.foreign_key_columns AS fkc ON fk.object_id = fkc.constraint_object_id
JOIN sys.tables AS pt ON fkc.parent_object_id = pt.object_id
JOIN sys.columns AS pc ON fkc.parent_object_id = pc.object_id AND fkc.parent_column_id = pc.column_id
JOIN sys.tables AS rt ON fkc.referenced_object_id = rt.object_id
JOIN sys.columns AS rc ON fkc.referenced_object_id = rc.object_id AND fkc.referenced_column_id = rc.column_id
ORDER BY pt.name, fk.name;

-- 4. Danh sách ràng buộc CHECK
SELECT t.name AS TenBang, cc.name AS TenCheck, cc.definition AS BieuThucKiemTra
FROM sys.check_constraints AS cc
JOIN sys.tables AS t ON cc.parent_object_id = t.object_id
ORDER BY t.name, cc.name;

-- 5. Danh sách UNIQUE index (loại trừ PK)
SELECT t.name AS TenBang, i.name AS TenUniqueIndex,
       STRING_AGG(c.name, ', ') WITHIN GROUP (ORDER BY ic.key_ordinal) AS CacCot
FROM sys.indexes AS i
JOIN sys.tables AS t ON i.object_id = t.object_id
JOIN sys.index_columns AS ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id AND ic.is_included_column = 0
JOIN sys.columns AS c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
WHERE i.is_unique = 1 AND i.is_primary_key = 0
GROUP BY t.name, i.name
ORDER BY t.name, i.name;
GO
