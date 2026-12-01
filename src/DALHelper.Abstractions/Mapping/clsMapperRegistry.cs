namespace DALHelper.Abstractions;

/// <summary>
/// سجل عام على مستوى العملية للماپرات المولدة يعبا بالكامل عبر كود تهيئة الموديول المولد الذي يعمل مرة واحدة لكل تجميعة قبل أي كود مستخدم
/// البحث هو ضربة قاموس واحدة مفتاحها نوع سي إل آر ولا يحصل أي انعكاس أعضاء إطلاقا بمسار الماپنج الحرج
/// </summary>
public static class clsMapperRegistry
{
    private static readonly Dictionary<Type, object> RowMappers = new();
    private static readonly Dictionary<Type, object> MultiResultSetMappers = new();
    private static readonly object Gate = new();

    /// <summary>يستدعى فقط من كود تهيئة الموديول المولد</summary>
    public static void RegisterRowMapper<T>(IRowMapper<T> mapper)
    {
        lock (Gate)
        {
            RowMappers[typeof(T)] = mapper;
        }
    }

    /// <summary>يستدعى فقط من كود تهيئة الموديول المولد</summary>
    public static void RegisterMultiResultSetMapper<T>(IMultiResultSetMapper<T> mapper)
    {
        lock (Gate)
        {
            MultiResultSetMappers[typeof(T)] = mapper;
        }
    }

    public static IRowMapper<T> GetRowMapper<T>()
    {
        if (RowMappers.TryGetValue(typeof(T), out var mapper))
            return (IRowMapper<T>)mapper;

        throw new InvalidOperationException(
            $"No generated row mapper was found for '{typeof(T).FullName}'. Ensure the " +
            "repository that queries this type is decorated with [clsGenerateMapper], is " +
            "declared 'partial', and that the project has been rebuilt so the " +
            "DALHelper source generator can run.");
    }

    public static IMultiResultSetMapper<T> GetMultiResultSetMapper<T>()
    {
        if (MultiResultSetMappers.TryGetValue(typeof(T), out var mapper))
            return (IMultiResultSetMapper<T>)mapper;

        throw new InvalidOperationException(
            $"No generated multi-result-set mapper was found for '{typeof(T).FullName}'. " +
            "Ensure the repository that queries this type is decorated with " +
            "[clsGenerateMapper], is declared 'partial', and that the project has been " +
            "rebuilt so the DALHelper source generator can run.");
    }
}
