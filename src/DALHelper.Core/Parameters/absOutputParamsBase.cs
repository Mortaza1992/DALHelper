namespace DALHelper.Core.Parameters;

/// <summary>
/// يضيف قراءة باراميتر الخرج والرجوع فوق absBaseParams مفيد فقط للمزودين اللي إجراءاتهم المخزنة تدعم باراميتر خرج أو دخل وخرج أو رجوع
/// clsSqlParams و clsMySqlParams و clsNpgsqlParams و clsOracleParams كلها ترث من هذا فكل المزودين الأربعة الحاليين يدعمون فعليا هذا النوع من الباراميتر
/// وجود هذا الكلاس كطبقة منفصلة اختيارية فوق absBaseParams يبقيه جاهزا لأي مزود مستقبلي لا يحتاج فعليا لباراميتر خرج فيرث absBaseParams مباشرة بدلا منه
/// </summary>
public abstract class absOutputParamsBase<TParameter, TSelf> : absBaseParams<TParameter, TSelf>
    where TParameter : System.Data.Common.DbParameter
    where TSelf : absOutputParamsBase<TParameter, TSelf>, new()
{
    protected absOutputParamsBase(int capacity = 8) : base(capacity)
    {
    }

    /// <summary>أول قيمة غير فارغة لباراميتر خرج أو رجوع كنوع قيمي</summary>
    public T? GetFirstOutput<T>() where T : struct
    {
        if (ParameterMap is null) return default;

        foreach (var parameter in ParameterMap.Values)
        {
            var value = GetParameterValue(parameter);
            if (value is not null && value != DBNull.Value)
                return (T)value;
        }

        return default;
    }

    /// <summary>أول قيمة غير فارغة لباراميتر خرج أو رجوع محولة لتعداد</summary>
    public T? GetFirstEnumOutput<T>() where T : Enum
    {
        if (ParameterMap is null) return default;

        foreach (var parameter in ParameterMap.Values)
        {
            var value = GetParameterValue(parameter);
            if (value is not null && value != DBNull.Value)
                return (T)Enum.ToObject(typeof(T), value);
        }

        return default;
    }

    /// <summary>أول قيمة غير فارغة لباراميتر خرج أو رجوع كنص</summary>
    public string? GetFirstStringOutput()
    {
        if (ParameterMap is null) return null;

        foreach (var parameter in ParameterMap.Values)
        {
            var value = GetParameterValue(parameter);
            if (value is not null && value != DBNull.Value)
                return (string)value;
        }

        return null;
    }
}
