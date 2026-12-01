using System.Data;

namespace DALHelper.Abstractions;

/// <summary>
/// ينفذ عمليات القراءة ويوجه النتيجة لماپر مولد وقت الترجمة بدون انعكاس مسجل للنوع تي
/// يقبل نوع الأمر صراحة بكل دالة نوع الأمر افتراضيا إجراء مخزن
/// CommandType.StoredProcedure
/// فهذا هو الاستخدام الأساسي المقصود من هذه الواجهة مرر CommandType.Text صراحة لتنفيذ نص سول عادي عبر نفس الدالة
/// </summary>
/// <remarks>
/// كل دالة ترجع clsDbResult بدل رمي الخطا مباشرة الأخطاء المؤقتة تعاد محاولتها تلقائيا حسب إعدادات إعادة المحاولة وتسجل دائما وحسب خيار الرمي عند الخطا إما ترمى كاستثناء أو تترك بخاصية الخطا بالنتيجة ليتفحصها المستدعي
/// كانت هذه الواجهة سابقا مقسومة لطبقتين IReadExecuter نصي فقط بلا باراميتر نوع أمر و IStoredProcedureReadExecuter تضيف الخيار فوقها لأن سكوليت كان المزود الوحيد بلا دعم للإجراءات المخزنة إطلاقا
/// بعد خروج سكوليت من المكتبة كليا صار كل مزود مسجل حاليا يدعم الإجراءات المخزنة فعلا فلم يبق سبب لطبقتين منفصلتين فدمجتا هنا بواجهة واحدة يستهلكها clsDatabaseProvider مباشرة
/// </remarks>
public interface IReadExecuter
{
    /// <summary>استراتيجية مجموعة نتيجة واحدة عبر جوين يتوقع صف واحد بالضبط</summary>
    Task<clsDbResult<T>> ExecuteSingleAsync<T>(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);

    /// <summary>استراتيجية مجموعة نتيجة واحدة عبر جوين لأي عدد من الصفوف أو الكيانات المجمعة</summary>
    Task<clsDbResult<List<T>>> ExecuteListAsync<T>(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// استراتيجية مجموعات نتائج متعددة عبر نكست ريزلت للهرميات العميقة يتوقع أن يرجع الاستعلام مجموعة نتيجة واحدة لكل مستوى بترتيب التصريح ويرجع أول كيان جذر مجمع
    /// </summary>
    Task<clsDbResult<T>> ExecuteMultiResultSetAsync<T>(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);

    /// <summary>نفس السابقة لكن ترجع كل كيانات الجذر</summary>
    Task<clsDbResult<List<T>>> ExecuteMultiResultSetListAsync<T>(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);

    Task<clsDbResult<TScalar>> ExecuteScalarAsync<TScalar>(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);
}
