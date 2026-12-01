namespace DALHelper.Abstractions;

/// <summary>
/// يوضع فوق كلاس مستودع جزئي حتى يطلب من مولد داتاهيلبر إنشاء ماپر بدون انعكاس لكل نوع كيان يستخدم بهذا المستودع
/// </summary>
/// <remarks>
/// الكلاس المزين يجب أن يكون جزئي المولد لا يضيف أعضاء للكلاس نفسه بل ينشئ كلاسات ماپر مستقلة داخل نفس التجميعة وجزئي مطلوب حتى يعيد المولد التشغيل بثقة كلما تغير أي جزء من التصريح
/// خاصية Provider توثيقية فقط للقارئ البشري لا يستخدمها المولد بمنطق التوليد إطلاقا لذلك هي اختيارية
/// null
/// لمستودعات مستقبلية محتملة لا تنتمي لتعداد enDbProviderType
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class clsGenerateMapperAttribute : Attribute
{
    /// <summary>نوع المزود المستهدف لأغراض التوثيق فقط قد تكون فارغة لمستودعات مستقبلية لا تنتمي لتعداد enDbProviderType</summary>
    public enDbProviderType? Provider { get; }

    /// <summary>يستخدم مع المزودين الأربعة الأعضاء بتعداد enDbProviderType</summary>
    public clsGenerateMapperAttribute(enDbProviderType provider)
    {
        Provider = provider;
    }

    /// <summary>يستخدم مع مستودعات مستقبلية محتملة لا تنتمي لتعداد enDbProviderType</summary>
    public clsGenerateMapperAttribute()
    {
        Provider = null;
    }
}
