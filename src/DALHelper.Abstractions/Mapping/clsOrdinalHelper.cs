using System.Data.Common;

namespace DALHelper.Abstractions;

/// <summary>
/// يحل رقم عمود بالاسم بدون حساسية لحالة الأحرف وبدون رمي خطا إن لم يوجد
/// يستدعيه الكود المولد فقط لحل كل رقم عمود مرة واحدة قبل حلقة الصفوف وليس داخلها راجع clsMapperRegistry للسبب نفسه بكونه عاما رغم أنه ليس جزءا من الاستخدام اليدوي المعتاد للمكتبة
/// </summary>
/// <remarks>
/// كانت هذه الوظيفة سابقا داخل IReader/clsDbReaderAdapter المحذوفين عبر Dictionary مبني مرة واحدة لكل مجموعة نتيجة ثم يُستعلَم منه بكل عمود بكل صف
/// بعد أن أصبح الكود المولد يحل كل رقم عمود مرة واحدة فقط قبل حلقة الصفوف كليا لم يعد هناك أي داع لقاموس أصلا فمسح خطي على أعمدة الصف الواحد أرخص من بناء قاموس لهذا العدد الصغير من الأعمدة عادة تحت العشرين عمودا
/// كما أن IReader نفسها حُذفت لأن DbDataReader وهي القاعدة المشتركة الفعلية لكل قارئ بكل مزودي أدو نت أصلا كافية وحدها دون أي غلاف إضافي فوقها
/// </remarks>
public static class clsOrdinalHelper
{
    public static bool TryGetOrdinal(DbDataReader reader, string columnName, out int ordinal)
    {
        var fieldCount = reader.FieldCount;
        for (var i = 0; i < fieldCount; i++)
        {
            // العمود الأول يفوز عند تكرار الاسم مثل أغلب مزودي أدو نت
            if (string.Equals(reader.GetName(i), columnName, StringComparison.OrdinalIgnoreCase))
            {
                ordinal = i;
                return true;
            }
        }

        ordinal = -1;
        return false;
    }
}
