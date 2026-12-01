namespace DALHelper.Core.Execution;

/// <summary>
/// يحول قيمة عمود مرتجعة من أدو نت (نوعها object دائما) لنوع تي المطلوب
/// </summary>
/// <remarks>
/// مسار سريع بمطابقة نمط (switch) صريحة للأنواع الشائعة int و long و string و Guid و decimal و DateTime و bool و double بدل المرور بـ Convert.ChangeType دائما وهي أبطأ نسبيا لأنها تفحص واجهة IConvertible بالانعكاس بكل استدعاء
/// الرجوع لـ Convert.ChangeType يبقى فقط للأنواع النادرة غير المدرجة هنا صراحة فلا شي ينكسر لأي نوع مهما كان فقط الأنواع الأكثر شيوعا تاخذ المسار الأسرع
/// </remarks>
internal static class clsScalarConverter
{
    public static T Convert<T>(object value)
    {
        var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

        // فحص مطابقة مباشرة أولا أرخص حالة لأنها الأكثر شيوعا فعليا القيمة القادمة من أدو نت غالبا مطابقة تماما لنوع العمود المتوقع
        if (value.GetType() == targetType)
            return (T)value;

        object converted = targetType == typeof(int) ? System.Convert.ToInt32(value)
            : targetType == typeof(long) ? System.Convert.ToInt64(value)
            : targetType == typeof(short) ? System.Convert.ToInt16(value)
            : targetType == typeof(byte) ? System.Convert.ToByte(value)
            : targetType == typeof(bool) ? System.Convert.ToBoolean(value)
            : targetType == typeof(decimal) ? System.Convert.ToDecimal(value)
            : targetType == typeof(double) ? System.Convert.ToDouble(value)
            : targetType == typeof(float) ? System.Convert.ToSingle(value)
            : targetType == typeof(DateTime) ? System.Convert.ToDateTime(value)
            : targetType == typeof(string) ? System.Convert.ToString(value)!
            : targetType == typeof(Guid) ? value is Guid g ? g : Guid.Parse((string)value)
            : System.Convert.ChangeType(value, targetType);

        return (T)converted;
    }
}
