namespace DALHelper.Core.Execution;

/// <summary>
/// عملية أدو نت فعلية واحدة تنفذها clsResilientExecutor عبر قيد جينيريك على ستراكت لا عبر Func مفوضة
/// </summary>
/// <remarks>
/// لماذا ستراكت وليس Func&lt;Task&lt;T&gt;&gt; كما كان سابقا
/// أي دالة مفوضة تلتقط متغيرات محلية كالاتصال ونص السول والباراميتر تخصص كلوجر جديدا على الكومة بكل استدعاء ناجح حتى لو لم يحصل أي خطا إطلاقا
/// بينما نوع جينيريك مقيد بـ where TOperation : struct, IDbOperation&lt;T&gt; يجعل المترجم يبني نسخة مختصة (specialized) من clsResilientExecutor.ExecuteAsync لكل نوع عملية على حدة وقت الترجمة فيستدعي InvokeAsync مباشرة بلا أي تعليب Boxing ولا تخصيص كومة إطلاقا هذا نمط معروف بمكتبات دوت نت عالية الأداء
/// كل شكل عملية بمشروع الكور (قراءة صف واحد قراءة قائمة تنفيذ غير استعلامي إلخ) يعرف ستراكت صغيرة خاصة به تنفذ هذه الواجهة بدل تكرار حلقة الريتراي بكل مكان
/// </remarks>
internal interface IDbOperation<T>
{
    Task<T> InvokeAsync();
}
