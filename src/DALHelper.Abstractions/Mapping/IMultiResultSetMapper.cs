using System.Data.Common;

namespace DALHelper.Abstractions;

/// <summary>
/// عقد ماپر بدون انعكاس لاستراتيجية مجموعات نتائج متعددة عبر نكست ريزلت تستهلك مجموعة نتيجة واحدة لكل مستوى بالهرمية أباء ثم أبناء ثم أحفاد ويجمع الرسم الكامل بالذاكرة عبر قواميس مفتاح أساسي وأجنبي مولدة كل تنفيذ يولده المترجم عبر مولد داتاهيلبر هذه الواجهة لا تنفذ يدويا أبدا
/// يعمل مباشرة فوق DbDataReader بلا أي طبقة وسيطة
/// </summary>
public interface IMultiResultSetMapper<T>
{
    /// <summary>يحول أول كيان ينتج عبر كل مجموعات النتائج أو القيمة الافتراضية إن لم يوجد شي</summary>
    Task<T?> MapAsync(DbDataReader reader, CancellationToken cancellationToken = default);

    /// <summary>يحول كل كيان جذر ينتج عبر كل مجموعات النتائج</summary>
    Task<List<T>> MapManyAsync(DbDataReader reader, CancellationToken cancellationToken = default);
}
