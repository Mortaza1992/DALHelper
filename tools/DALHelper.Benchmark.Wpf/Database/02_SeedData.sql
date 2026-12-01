-- =====================================================================
-- DALHelper.Benchmark - سكربت تعبئة البيانات
-- شغل 01_CreateSchema.sql أولا ثم هذا الملف
-- قابل لإعادة التشغيل بأمان يفرغ الجداول الثلاثة أولا ثم يعيد تعبئتها
-- =====================================================================

USE DALHelperBenchmark;
GO

SET NOCOUNT ON;

DELETE FROM dbo.Children;
DELETE FROM dbo.Parents;
DELETE FROM dbo.GrandParents;
DBCC CHECKIDENT ('dbo.Children', RESEED, 0);
DBCC CHECKIDENT ('dbo.Parents', RESEED, 0);
DBCC CHECKIDENT ('dbo.GrandParents', RESEED, 0);
GO

DECLARE @GrandParentCount INT = 100;
DECLARE @g INT = 1;
DECLARE @GrandParentId INT;
DECLARE @ParentCount INT;
DECLARE @p INT;
DECLARE @ParentId INT;
DECLARE @ChildCount INT;
DECLARE @c INT;

WHILE @g <= @GrandParentCount
BEGIN
    INSERT INTO dbo.GrandParents (Name) VALUES (CONCAT(N'GrandParent ', @g));
    SET @GrandParentId = SCOPE_IDENTITY();

    -- كل جد يحصل على عدد آباء عشوائي بين 3 و8 يضمن هذا وجود أب واحد على الأقل دائما فيصح استخدام INNER JOIN بالإجراءات بلا أي صف يتيم يفوته
    SET @ParentCount = 3 + ABS(CHECKSUM(NEWID())) % 6;
    SET @p = 1;

    WHILE @p <= @ParentCount
    BEGIN
        INSERT INTO dbo.Parents (GrandParentId, Name) VALUES (@GrandParentId, CONCAT(N'Parent ', @GrandParentId, N'.', @p));
        SET @ParentId = SCOPE_IDENTITY();

        -- كل أب يحصل على عدد أبناء عشوائي بين 3 و8 لنفس السبب أعلاه
        SET @ChildCount = 3 + ABS(CHECKSUM(NEWID())) % 6;
        SET @c = 1;

        WHILE @c <= @ChildCount
        BEGIN
            INSERT INTO dbo.Children (ParentId, Name) VALUES (@ParentId, CONCAT(N'Child ', @ParentId, N'.', @c));
            SET @c += 1;
        END

        SET @p += 1;
    END

    SET @g += 1;
END
GO

-- ملخص سريع للتحقق من حجم البيانات المدخلة فعليا
SELECT
    (SELECT COUNT(*) FROM dbo.GrandParents) AS GrandParentsCount,
    (SELECT COUNT(*) FROM dbo.Parents)      AS ParentsCount,
    (SELECT COUNT(*) FROM dbo.Children)     AS ChildrenCount;
GO
