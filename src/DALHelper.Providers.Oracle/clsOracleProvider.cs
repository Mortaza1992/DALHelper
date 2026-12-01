namespace DALHelper.Providers.Oracle;

/// <summary>
/// نقطة إشارة عامة صريحة الغرض الوحيد منها ضمان تحميل هذه التجميعة فعليا وقت التشغيل
/// راجع ملاحظات clsSqlServerProvider بمشروع مزود سيكوال سيرفر لشرح كامل لسبب الحاجة لهذا الصنف
/// </summary>
public static class clsOracleProvider
{
    public static void EnsureLoaded()
    {
        clsOracleModuleInitializer.Initialize();
    }
}
