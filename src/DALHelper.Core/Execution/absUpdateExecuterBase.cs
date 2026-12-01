using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>أساس منفذ التحديث لكل مزود يرث منطق التنفيذ الفعلي بالكامل من absNonQueryExecuterBase</summary>
/// <remarks>
/// كان يوجد سابقا صنف فرعي ثان منفصل هنا absStoredProcedureUpdateExecuterBase يضيف الخيار المقبول لنوع الأمر لأن سكوليت كان المزود الوحيد بلا دعم للإجراءات المخزنة إطلاقا
/// بعد خروج سكوليت من المكتبة كليا لم يبق سبب لصنفين فحذف ذلك الصنف الفرعي فهذا الأساس وحده يكفي الآن
/// </remarks>
internal abstract class absUpdateExecuterBase : absNonQueryExecuterBase, IUpdateExecuter
{
    protected absUpdateExecuterBase(clsExecuterDependencies deps) : base(deps)
    {
    }
}
