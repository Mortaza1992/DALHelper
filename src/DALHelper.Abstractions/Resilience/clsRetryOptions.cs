namespace DALHelper.Abstractions;

/// <summary>
/// يحدد كم مرة وبأي تباعد تعاد محاولة العملية بعد فشل مؤقت يمرر مرة واحدة لكل نسخة من clsDatabaseProvider وكل عملية تنفذ عبرها تشارك نفس السياسة بدل تمريرها لكل استدعاء على حدة حتى لا تكبر توقيعات دوال التنفيذ أكثر
/// </summary>
public sealed record clsRetryOptions
{
    /// <summary>عدد المحاولات الإضافية بعد الفشل الأول صفر يعطل إعادة المحاولة كليا</summary>
    public int MaxRetryAttempts { get; init; } = 3;

    /// <summary>التاخير قبل أول إعادة محاولة</summary>
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>يضرب التاخير الأولي بعد كل محاولة إعادة لاحقة تباعد أسي</summary>
    public double BackoffMultiplier { get; init; } = 2.0;

    /// <summary>حد أعلى لأي تاخير محسوب مهما بلغ عدد المحاولات</summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>سياسة المكتبة الافتراضية حتى ثلاث محاولات تبدا من مئتي ميلي ثانية وتتضاعف بحد أقصى خمس ثواني</summary>
    public static clsRetryOptions Default { get; } = new();

    /// <summary>بدون إعادة محاولة الفشل الأول سواء مؤقت أو دائم يعتبر نهائيا</summary>
    public static clsRetryOptions None { get; } = new() { MaxRetryAttempts = 0 };

    public TimeSpan ComputeDelay(int attemptNumber)
    {
        var raw = InitialDelay.TotalMilliseconds * Math.Pow(BackoffMultiplier, Math.Max(0, attemptNumber - 1));
        var capped = Math.Min(raw, MaxDelay.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(capped);
    }
}
