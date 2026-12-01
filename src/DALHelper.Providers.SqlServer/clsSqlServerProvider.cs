namespace DALHelper.Providers.SqlServer;

/// <summary>
/// نقطة إشارة عامة صريحة الغرض الوحيد منها ضمان تحميل هذه التجميعة فعليا وقت التشغيل
/// </summary>
/// <remarks>
/// دوت نت لا يحمل أي تجميعة للذاكرة إلا إذا أشار كود مصرف فعلا لعضو منها فمجرد وجود
/// ProjectReference
/// أو
/// PackageReference
/// بمشروعك لا يضمن التحميل الفعلي وقت التشغيل إطلاقا حتى لو نسخ المصرف ملف الـ dll نفسه لمجلد الإخراج
/// بما أن هذا المزود يسجل نفسه تلقائيا فقط عند تحميل تجميعته فعليا عبر
/// ModuleInitializer
/// فمستهلك يعتمد على DALHelper.Abstractions فقط دون الإشارة لأي نوع من هذا المزود مباشرة
/// وهذا هو الاستخدام الصحيح والمعتاد تماما لا يسبب بالضرورة تحميل هذه التجميعة إطلاقا
/// فيفشل clsDatabaseProvider وقت الإنشاء برسالة عدم وجود تسجيل رغم أن المرجع موجود فعلا بالمشروع
/// الحل استدعاء EnsureLoaded مرة واحدة فقط أثناء بدء التطبيق قبل أي استخدام لـ
/// clsDatabaseProvider
/// مع
/// enDbProviderType.SqlServer
/// جسمها يستدعي تسجيل الموديول صراحة أيضا كضمان مضاعف وليس فقط انتظار عمل
/// ModuleInitializer
/// وهذا آمن تماما عند التكرار فالتسجيل نفسه مجرد استبدال قيمة بقاموس بلا أي أثر جانبي آخر
/// </remarks>
public static class clsSqlServerProvider
{
    public static void EnsureLoaded()
    {
        clsSqlServerModuleInitializer.Initialize();
    }
}
