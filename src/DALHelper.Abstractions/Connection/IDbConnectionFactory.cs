using System.Data.Common;

namespace DALHelper.Abstractions;

/// <summary>
/// ينشئ اتصالات أدو نت خاصة بكل مزود كل تجميعة مزود تنفذ واحدة فقط منها وتسجل نفسها بسجل المزودين
/// وهذه هي نقطة التوسع التي تسمح بدعم قاعدة بيانات جديدة كليا بدون أي تعديل على الأساسيات أو الكور
/// </summary>
public interface IDbConnectionFactory
{
    /// <summary>
    /// اسم المزود لأغراض التشخيص ورسائل الخطا فقط
    /// نوع نصي حر وليس enDbProviderType عمدا حتى تستطيع أي تجميعة مزود مستقبلية تنفيذ هذه الواجهة والاستفادة من نفس منطق أدو نت المشترك بداتاهيلبر كور حتى لو لم تنضم لهذا التعداد بالذات
    /// </summary>
    string ProviderName { get; }

    /// <summary>هل يدعم هذا المزود الإجراءات المخزنة</summary>
    bool SupportsStoredProcedures { get; }

    DbConnection CreateConnection(string connectionString);

    /// <summary>
    /// نقطة تعديل خاصة بكل مزود لا يمكن التعبير عنها بشكل عام مثل خاصية باين باي نيم عند أوراكل
    /// التنفيذ الافتراضي يجب أن لا يفعل شي
    /// </summary>
    void ConfigureCommand(DbCommand command);
}
