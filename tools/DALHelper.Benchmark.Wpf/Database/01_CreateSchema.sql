-- =====================================================================
-- DALHelper.Benchmark - سكربت إنشاء قاعدة البيانات والجداول والإجراءات
-- =====================================================================
-- شغل هذا الملف مرة واحدة أولا ثم 02_SeedData.sql بعده
-- الهرمية هنا GrandParents -> Parents -> Children بمفاتيح أساسية مسماة
-- بالاصطلاح النمطي {اسم النوع}Id على كل مستوى حتى يعمل استعلام الجوين
-- الواحد بلا أي تصادم أسماء أعمدة فكل مستوى له اسم مفتاح مختلف تماما
-- راجع تعليقات Entities/Family.cs بمشروع المقارنة نفسه للتفصيل الكامل
-- حول هذا القيد وحول سبب استعارة أعمدة الاسم لأسماء مختلفة أيضا
-- =====================================================================

IF DB_ID('DALHelperBenchmark') IS NULL
BEGIN
    CREATE DATABASE DALHelperBenchmark;
END
GO

USE DALHelperBenchmark;
GO

-- ---------------------------------------------------------------------
-- الجداول
-- ---------------------------------------------------------------------

IF OBJECT_ID('dbo.Children', 'U') IS NOT NULL DROP TABLE dbo.Children;
IF OBJECT_ID('dbo.Parents', 'U') IS NOT NULL DROP TABLE dbo.Parents;
IF OBJECT_ID('dbo.GrandParents', 'U') IS NOT NULL DROP TABLE dbo.GrandParents;
GO

CREATE TABLE dbo.GrandParents
(
    GrandParentId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL
);
GO

CREATE TABLE dbo.Parents
(
    ParentId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    GrandParentId INT NOT NULL REFERENCES dbo.GrandParents(GrandParentId),
    Name NVARCHAR(100) NOT NULL
);
GO

CREATE TABLE dbo.Children
(
    ChildId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ParentId INT NOT NULL REFERENCES dbo.Parents(ParentId),
    Name NVARCHAR(100) NOT NULL
);
GO

CREATE NONCLUSTERED INDEX IX_Parents_GrandParentId ON dbo.Parents(GrandParentId);
CREATE NONCLUSTERED INDEX IX_Children_ParentId ON dbo.Children(ParentId);
GO

-- ---------------------------------------------------------------------
-- الإجراءات المخزنة الستة كل سيناريو بالمقارنة له إجراء مخصص
-- المكتبة و Dapper يستدعيان نفس الإجراء بنفس الاسم لضمان مقارنة عادلة
-- ---------------------------------------------------------------------

IF OBJECT_ID('dbo.usp_GetChildrenCount', 'P') IS NOT NULL DROP PROCEDURE dbo.usp_GetChildrenCount;
GO
-- السيناريو الأول قيمة سكالار بسيطة
CREATE PROCEDURE dbo.usp_GetChildrenCount
AS
BEGIN
    SET NOCOUNT ON;
    SELECT COUNT(*) FROM dbo.Children;
END
GO

IF OBJECT_ID('dbo.usp_GetParentById', 'P') IS NOT NULL DROP PROCEDURE dbo.usp_GetParentById;
GO
-- السيناريو الثاني صف واحد بسيط بلا أي تركيب أو هرمية
CREATE PROCEDURE dbo.usp_GetParentById
    @ParentId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ParentId, GrandParentId, Name
    FROM dbo.Parents
    WHERE ParentId = @ParentId;
END
GO

IF OBJECT_ID('dbo.usp_GetFamilyByIdViaJoin', 'P') IS NOT NULL DROP PROCEDURE dbo.usp_GetFamilyByIdViaJoin;
GO
-- السيناريو الثالث هرمية جد واحد كامل عبر جوين واحد مجموعة نتيجة واحدة فقط
-- عمودا GrandParentId و ParentId المكررين ضمنيا بصفوف الأبناء والأحفاد لم يعادا اختيارهما عمدا
-- فقيمتاهما مطابقتان دائما لعمود الجذر المقابل بنفس الاسم بالضبط بالصف المجوين
-- أما أعمدة الاسم الثلاثة فمستعارة لأسماء مختلفة تماما GrandParentName / ParentName / ChildName
-- عمدا فقيمها مختلفة فعليا لكل مستوى بعكس GrandParentId فلو تشاركت هذه الأعمدة اسما واحدا (Name)
-- لقرأ كل من ماپر داتاهيلبر وأي كود ADO.NET خام يعتمد البحث بالاسم أول عمود بهذا الاسم فقط
-- للمستويات الثلاث فيظهر اسم الجد مكان اسم الأب واسم الابن خطا صامتا يصعب اكتشافه
CREATE PROCEDURE dbo.usp_GetFamilyByIdViaJoin
    @GrandParentId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT gp.GrandParentId, gp.Name AS GrandParentName,
           p.ParentId, p.Name AS ParentName,
           c.ChildId, c.Name AS ChildName
    FROM dbo.GrandParents gp
    INNER JOIN dbo.Parents p ON p.GrandParentId = gp.GrandParentId
    INNER JOIN dbo.Children c ON c.ParentId = p.ParentId
    WHERE gp.GrandParentId = @GrandParentId
    ORDER BY gp.GrandParentId, p.ParentId, c.ChildId;
END
GO

IF OBJECT_ID('dbo.usp_GetFamilyByIdViaNextResult', 'P') IS NOT NULL DROP PROCEDURE dbo.usp_GetFamilyByIdViaNextResult;
GO
-- السيناريو الرابع نفس هرمية الجد الواحد لكن عبر ثلاث مجموعات نتائج منفصلة
-- لا تصادم أسماء ممكن هنا أصلا فكل مستوى بمجموعة نتيجة مستقلة لكن الاستعارة لنفس اسمي الخاصية الجديدين إلزامية بكل الأحوال
CREATE PROCEDURE dbo.usp_GetFamilyByIdViaNextResult
    @GrandParentId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT GrandParentId, Name AS GrandParentName FROM dbo.GrandParents WHERE GrandParentId = @GrandParentId;

    SELECT p.ParentId, p.GrandParentId, p.Name AS ParentName
    FROM dbo.Parents p
    WHERE p.GrandParentId = @GrandParentId;

    SELECT c.ChildId, c.ParentId, c.Name AS ChildName
    FROM dbo.Children c
    INNER JOIN dbo.Parents p ON c.ParentId = p.ParentId
    WHERE p.GrandParentId = @GrandParentId;
END
GO

IF OBJECT_ID('dbo.usp_GetAllFamiliesViaJoin', 'P') IS NOT NULL DROP PROCEDURE dbo.usp_GetAllFamiliesViaJoin;
GO
-- السيناريو الخامس كل العائلات دفعة واحدة عبر جوين واحد بلا أي تصفية نفس ملاحظة استعارة الاسم أعلاه
CREATE PROCEDURE dbo.usp_GetAllFamiliesViaJoin
AS
BEGIN
    SET NOCOUNT ON;
    SELECT gp.GrandParentId, gp.Name AS GrandParentName,
           p.ParentId, p.Name AS ParentName,
           c.ChildId, c.Name AS ChildName
    FROM dbo.GrandParents gp
    INNER JOIN dbo.Parents p ON p.GrandParentId = gp.GrandParentId
    INNER JOIN dbo.Children c ON c.ParentId = p.ParentId
    ORDER BY gp.GrandParentId, p.ParentId, c.ChildId;
END
GO

IF OBJECT_ID('dbo.usp_GetAllFamiliesViaNextResult', 'P') IS NOT NULL DROP PROCEDURE dbo.usp_GetAllFamiliesViaNextResult;
GO
-- السيناريو السادس كل العائلات دفعة واحدة عبر ثلاث مجموعات نتائج منفصلة بلا أي تصفية
CREATE PROCEDURE dbo.usp_GetAllFamiliesViaNextResult
AS
BEGIN
    SET NOCOUNT ON;
    SELECT GrandParentId, Name AS GrandParentName FROM dbo.GrandParents;
    SELECT ParentId, GrandParentId, Name AS ParentName FROM dbo.Parents;
    SELECT ChildId, ParentId, Name AS ChildName FROM dbo.Children;
END
GO

PRINT 'تم إنشاء قاعدة البيانات DALHelperBenchmark والجداول والإجراءات الستة بنجاح';
GO
