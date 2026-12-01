namespace DALHelper.Abstractions;

/// <summary>
/// يقرر هل الاستثناء الملتقط يمثل حالة مؤقتة مثل انقطاع شبكة أو تعليق تبادل أو عدم توفر لحظي تستحق إعادة المحاولة أو حالة دائمة مثل سول خاطئ أو مخالفة قيد أو فشل مصادقة حيث إعادة المحاولة ستفشل بنفس الشكل
/// كل مزود يوفر تنفيذه الخاص وهذه نقطة توسع حقيقية بنفس مستوى IDbConnectionFactory
/// </summary>
public interface ITransientErrorClassifier
{
    bool IsTransient(Exception exception);
}
