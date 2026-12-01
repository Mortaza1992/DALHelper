using System.Collections;
using System.Data.Common;
using System.Runtime.CompilerServices;
using DALHelper.Abstractions;

namespace DALHelper.Core.Parameters;

/// <summary>
/// المنطق المشترك خلف كل باني باراميتر خاص بمزود قائمة قابلة للنمو من نسخ مبنية مسبقا من نوع الباراميتر الأصلي للمزود بالإضافة لبحث بالاسم بدون حساسية لحالة الأحرف
/// </summary>
/// <remarks>
/// ينفذ قائمة للقراءة فقط من نوع دي بي بارامتر وليس فقط النوع الخاص بالمزود تحديدا حتى تستطيع نسخة منه أن تمرر مباشرة كباراميتر لأي دالة تنفيذ كلاس بناء الأوامر يتعرف على هذا النوع ويربط كل باراميتر كما هو بدون المرور بمسار الربط العام فلا يضيع أي إعداد خاص ضبطته أثناء البناء
/// </remarks>
/// <typeparam name="TParameter">نوع باراميتر أدو نت الأصلي للمزود</typeparam>
/// <typeparam name="TSelf">نوع الباني الفعلي نفسه حتى تتسلسل استدعاءات الإضافة بنفس النوع</typeparam>
public abstract class absBaseParams<TParameter, TSelf> : IParams, IReadOnlyList<DbParameter>
    where TParameter : DbParameter
    where TSelf : absBaseParams<TParameter, TSelf>, new()
{
    protected readonly List<TParameter> ParameterList;
    protected Dictionary<string, TParameter>? ParameterMap;

    protected absBaseParams(int capacity = 8) => ParameterList = new List<TParameter>(capacity);

    /// <summary>ينشئ باني فارغ لسعة بداية محددة استخدم المنشئ مباشرة</summary>
    public static TSelf New() => new();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected void AddInternal(TParameter parameter)
    {
        ParameterList.Add(parameter);
        ParameterMap ??= new Dictionary<string, TParameter>(StringComparer.OrdinalIgnoreCase);
        ParameterMap[GetParameterName(parameter)] = parameter;
    }

    /// <summary>يرجع اسم الباراميتر الخاص بهذا المزود متضمنا بادئته</summary>
    protected abstract string GetParameterName(TParameter parameter);

    /// <summary>يطبع اسم بحث مقدم من المستخدم على اصطلاح هذا المزود مثل إضافة البادئة إن لم توجد</summary>
    protected abstract string NormalizeName(string name);

    protected abstract object? GetParameterValue(TParameter parameter);

    /// <summary>يقرا قيمة باراميتر حالية عبر اسمه مفيد خصوصا لباراميتر الخرج بعد التنفيذ</summary>
    public T? Get<T>(string name)
    {
        if (ParameterMap is null) return default;

        name = NormalizeName(name);
        if (!ParameterMap.TryGetValue(name, out var parameter))
            return default;

        var value = GetParameterValue(parameter);
        if (value is null || value == DBNull.Value)
            return default;

        return (T)value;
    }

    public int Count => ParameterList.Count;

    /// <summary>مفهرس قوي النوع لمن يملك مرجعا فعليا للباني</summary>
    public TParameter this[int index] => ParameterList[index];

    DbParameter IReadOnlyList<DbParameter>.this[int index] => ParameterList[index];

    public TParameter[] ToArray() => ParameterList.ToArray();

    public IEnumerator<DbParameter> GetEnumerator()
    {
        foreach (var parameter in ParameterList)
            yield return parameter;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public static implicit operator TParameter[]?(absBaseParams<TParameter, TSelf>? parameters) => parameters?.ToArray();
}
