namespace DALHelper.Abstractions;

/// <summary>
/// وصف منظم لسبب فشل clsDbResult يعبا سواء تحول الفشل لاستثناء مرمي أم لا حتى يستطيع المستدعي الذي يفضل نمط النتيجة معرفة ما حصل دون الحاجة لتراي كاج إطلاقا
/// </summary>
public sealed record clsDbOperationError(
    string Message,
    Exception Exception,
    bool WasTransient,
    int AttemptCount,
    string OperationName)
{
    public override string ToString() =>
        $"{OperationName} failed after {AttemptCount} attempt(s){(WasTransient ? " (transient)" : "")}: {Message}";
}
