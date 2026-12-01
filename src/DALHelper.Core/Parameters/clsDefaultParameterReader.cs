using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using DALHelper.Abstractions;

namespace DALHelper.Core.Parameters;

/// <summary>
/// يقرا كائن الباراميتر المقدم من المستدعي ويحوله لمجموعة موحدة للأنواع العادية والمجهولة يبنى مصل عبارة معبرة مجمعة مرة واحدة لكل نوع وقت التشغيل ويخزن دائما فكل استدعاء لاحق بنفس شكل الباراميتر يدفع فقط تكلفة استدعاء تفويض مجمع بدون أي بحث انعكاسي مرة أخرى
/// هذا يبقى منفصلا عمدا عن مسار المخرجات المولد وقت الترجمة بدون انعكاس كليا لأن شكل باراميتر الدخل نادرا ما يعرف وقت ترجمة المستودع
/// </summary>
internal sealed class clsDefaultParameterReader : IDbParameterReader
{
    private static readonly ConcurrentDictionary<Type, Func<object, IReadOnlyList<DbParameterValue>>> AccessorCache = new();

    public IReadOnlyList<DbParameterValue> Read(object? parameters)
    {
        switch (parameters)
        {
            case null:
                return Array.Empty<DbParameterValue>();

            case IReadOnlyDictionary<string, object?> readOnlyDictionary:
                return readOnlyDictionary
                    .Select(kvp => new DbParameterValue(kvp.Key, kvp.Value))
                    .ToArray();

            case IDictionary<string, object?> dictionary:
                return dictionary
                    .Select(kvp => new DbParameterValue(kvp.Key, kvp.Value))
                    .ToArray();

            default:
                var accessor = AccessorCache.GetOrAdd(parameters.GetType(), BuildAccessor);
                return accessor(parameters);
        }
    }

    private static Func<object, IReadOnlyList<DbParameterValue>> BuildAccessor(Type type)
    {
        var properties = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

        var instanceParam = Expression.Parameter(typeof(object), "instance");
        var typedInstance = Expression.Convert(instanceParam, type);
        var ctor = typeof(DbParameterValue).GetConstructor(new[] { typeof(string), typeof(object) })!;

        var elements = properties
            .Select(p =>
            {
                var propertyAccess = Expression.Property(typedInstance, p);
                var boxedValue = Expression.Convert(propertyAccess, typeof(object));
                return (Expression)Expression.New(ctor, Expression.Constant(p.Name), boxedValue);
            })
            .ToArray();

        var arrayInit = Expression.NewArrayInit(typeof(DbParameterValue), elements);
        var lambda = Expression.Lambda<Func<object, IReadOnlyList<DbParameterValue>>>(arrayInit, instanceParam);
        return lambda.Compile();
    }
}
