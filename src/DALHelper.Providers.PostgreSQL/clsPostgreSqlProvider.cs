namespace DALHelper.Providers.PostgreSQL;

/// <summary>
/// نقطة إشارة عامة صريحة الغرض الوحيد منها ضمان تحميل هذه التجميعة فعليا وقت التشغيل
/// راجع ملاحظات clsSqlServerProvider بمشروع مزود سيكوال سيرفر لشرح كامل لسبب الحاجة لهذا الصنف
/// </summary>
public static class clsPostgreSqlProvider
{
    public static void EnsureLoaded()
    {
        clsPostgreSqlModuleInitializer.Initialize();
    }
}
