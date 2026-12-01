namespace DALHelper.Abstractions;

/// <summary>
/// يتحكم هل العملية الفاشلة سواء بعد استنفاذ المحاولات لخطا مؤقت أو فورا لخطا دائم ترمي clsDbOperationException أو فقط ترجع clsDbResult فاشلة
/// الخطا يسجل دائما بغض النظر وهذا الخيار يتحكم فقط هل يرمى أيضا أم لا
/// </summary>
/// <remarks>
/// خيار الرمي عند الخطا يكون صحيح افتراضيا عندما تكون داتاهيلبر كور نفسها بنيت بوضع ديبج وخطا عندما تبنى بوضع ريليز فشل صاخب وفوري وقت التطوير وتدهور رشيق دون انهيار للنظام وقت الإنتاج
/// هذا الافتراضي موثوق فقط عندما تشار المكتبة عبر مرجع مشروع مباشر مثلما يفعل مشروع العينة هنا أما عند توزيعها كحزمة مبنية مسبقا فالافتراضي يعكس إعداد بناء الحزمة نفسها وليس التطبيق المستهلك لذلك يفضل تعيين هذا الخيار صراحة عند بدء التشغيل بهذه الحالة
/// </remarks>
public static class clsDbExecutionOptions
{
#if DEBUG
    private const bool DefaultThrowOnError = true;
#else
    private const bool DefaultThrowOnError = false;
#endif

    public static bool ThrowOnError { get; set; } = DefaultThrowOnError;
}
