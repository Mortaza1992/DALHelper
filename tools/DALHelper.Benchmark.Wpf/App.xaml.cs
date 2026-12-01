using System.Windows;
using DALHelper.Providers.SqlServer;

namespace DALHelper.Benchmark.Wpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // ضروري هنا تحديدا لأن بقية كود هذا المشروع يعتمد على DALHelper.Abstractions فقط
        // (كما يجب) ولا يشير لأي نوع من DALHelper.Providers.SqlServer مباشرة بأي مكان آخر
        // فبدون هذا الاستدعاء الصريح قد لا تحمل تلك التجميعة إطلاقا وقت التشغيل رغم وجود
        // مرجع المشروع لها فيفشل clsDatabaseProvider وقت الإنشاء بخطا عدم وجود تسجيل
        // راجع ملاحظات clsSqlServerProvider بمشروع المزود للتفصيل الكامل لسبب هذا القيد
        clsSqlServerProvider.EnsureLoaded();
    }
}
