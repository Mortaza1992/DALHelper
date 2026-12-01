using System.Data;

namespace DALHelper.Abstractions;

/// <summary>
/// ينفذ عمليات الإدخال يقبل نوع الأمر صراحة بكل دالة نوع الأمر افتراضيا إجراء مخزن
/// CommandType.StoredProcedure
/// فهذا هو الاستخدام الأساسي المقصود من هذه الواجهة مرر CommandType.Text صراحة لتنفيذ نص سول عادي عبر نفس الدالة
/// </summary>
/// <remarks>
/// كانت هذه الواجهة سابقا مقسومة لطبقتين ICreateExecuter نصي فقط بلا باراميتر نوع أمر و IStoredProcedureCreateExecuter تضيف الخيار فوقها لأن سكوليت كان المزود الوحيد بلا دعم للإجراءات المخزنة إطلاقا
/// بعد خروج سكوليت من المكتبة كليا صار كل مزود مسجل حاليا يدعم الإجراءات المخزنة فعلا فلم يبق سبب لطبقتين منفصلتين فدمجتا هنا بواجهة واحدة يستهلكها clsDatabaseProvider مباشرة
/// أي مزود مستقبلي فعلي لا يدعم الإجراءات المخزنة يرمي استثناء واضحا وقت تسجيل نفسه بدل الحصول على واجهة أضعف صامتة راجع ملاحظات clsCommandBuilder.Create
/// </remarks>
public interface ICreateExecuter
{
    Task<clsDbResult<int>> ExecuteAsync(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// ينفذ إدخال يجب أن يرجع نص السول فيه المفتاح المولد كنتيجة سكالار مثل إضافة سيليكت سكوب آيدنتيتي بسيكوال سيرفر أو ريتيرنينج آيدي ببوستجرس أو سيليكت لاست إنسيرت آيدي بماي سيكوال
    /// المكتبة لا تعدل السول لإضافة صيغة إرجاع المفتاح تلقائيا
    /// </summary>
    Task<clsDbResult<TKey>> ExecuteAndReturnKeyAsync<TKey>(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);
}
