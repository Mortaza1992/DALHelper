namespace DALHelper.Abstractions;

/// <summary>
/// الشكل الموحد لإرجاع نتيجة كل عملية تنفيذ بهذه المكتبة النجاح والبيانات يعبان عند النجاح والخطا يعبا عند الفشل بغض النظر هل تسبب الفشل أيضا برمي استثناء أم لا فالمستدعي الذي يفضل فحص النجاح بدل التقاط استثناء لا يحتاج ذلك أبدا
/// </summary>
/// <remarks>
/// كان هذا النوع سابقا sealed class فيخصص كائنا جديدا بالكومة بكل عملية ناجحة أو فاشلة
/// بلا استثناء بينما هو فعليا لا يحتاج أي هوية مرجعية ولا تحوير بعد بنائه لذلك حُوّل لـ readonly struct لإزالة ذلك التخصيص كليا
/// المنشئ يبقى خاصا والبناء يمر فقط عبر Ok و Fail حتى لا تتسرب نسخة افتراضية غير مقصودة Success=false بلا خطا مسجل فيها
/// </remarks>
public readonly struct clsDbResult<T>
{
    public bool Success { get; }

    /// <summary>نتيجة العملية عند النجاح فارغة عند الفشل تحقق من النجاح أولا</summary>
    public T? Data { get; }

    /// <summary>فارغ عند النجاح ويعبا عند الفشل</summary>
    public clsDbOperationError? Error { get; }

    private clsDbResult(bool success, T? data, clsDbOperationError? error)
    {
        Success = success;
        Data = data;
        Error = error;
    }

    public static clsDbResult<T> Ok(T? data) => new(true, data, null);

    public static clsDbResult<T> Fail(clsDbOperationError error) => new(false, default, error);

    /// <summary>يرجع البيانات عند النجاح ويرمي clsDbOperationException عند الفشل بغض النظر عن خيار الرمي عند الخطا</summary>
    public T? GetDataOrThrow() => Success ? Data : throw new clsDbOperationException(Error!);
}
