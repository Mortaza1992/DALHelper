using System.ComponentModel;

namespace DALHelper.Benchmark.Wpf.Benchmarking;

/// <summary>
/// نتيجة سيناريو واحد بالمقارنة الثلاثية يعبا كل حقل فقط إن شُغل الطرف المقابل له فعلا
/// ينفذ INotifyPropertyChanged حتى تتحدث شبكة النتائج بالواجهة تدريجيا كل سيناريو ينتهي دون انتظار الكل
/// </summary>
/// <remarks>
/// كل طرف (ADO.NET أو داتاهيلبر أو دابر) له مدة نجاح ورسالة فشل منفصلتان تماما لا رقم فقط
/// فسيناريو واحد فاشل بطرف واحد (مثلا انتهاء مهلة أمر بسيناريو القائمة الثقيل) لم يعد يوقف بقية السيناريوهات ولا بقية الأطراف عن التشغيل إطلاقا كل استدعاء بـclsBenchmarkRunner معزول بمحاولة والتقاط خاص به الآن
/// فارغة كلتاهما يعني السيناريو لم يشغل لهذا الطرف بعد لا نجاحا ولا فشلا
/// </remarks>
public sealed class clsBenchmarkResult : INotifyPropertyChanged
{
    private long? _adoNetMs;
    private long? _dalHelperMs;
    private long? _dapperMs;
    private string? _adoNetError;
    private string? _dalHelperError;
    private string? _dapperError;

    public required string ScenarioName { get; init; }

    /// <summary>مدة تنفيذ كل السيناريو (كل التكرارات) عبر ADO.NET الخام بالميلي ثانية خط الأساس النظري الأسرع null إن لم ينجح</summary>
    public long? AdoNetMs => _adoNetMs;

    /// <summary>مدة تنفيذ كل السيناريو (كل التكرارات) عبر داتاهيلبر بالميلي ثانية null إن لم ينجح</summary>
    public long? DALHelperMs => _dalHelperMs;

    /// <summary>مدة تنفيذ كل السيناريو (كل التكرارات) عبر دابر بالميلي ثانية null إن لم ينجح</summary>
    public long? DapperMs => _dapperMs;

    /// <summary>النص المعروض بالشبكة لعمود ADO.NET الرقم عند النجاح أو ملخص الخطا عند الفشل أو شرطة قبل التشغيل</summary>
    public string AdoNetDisplay => FormatCell(_adoNetMs, _adoNetError);

    /// <summary>النص المعروض بالشبكة لعمود داتاهيلبر الرقم عند النجاح أو ملخص الخطا عند الفشل أو شرطة قبل التشغيل</summary>
    public string DALHelperDisplay => FormatCell(_dalHelperMs, _dalHelperError);

    /// <summary>النص المعروض بالشبكة لعمود دابر الرقم عند النجاح أو ملخص الخطا عند الفشل أو شرطة قبل التشغيل</summary>
    public string DapperDisplay => FormatCell(_dapperMs, _dapperError);

    /// <summary>يسجل نتيجة استدعاء ADO.NET لهذا السيناريو نجاحا (ms غير فارغة) أو فشلا (error غير فارغة) الاثنان معا لا يمررا أبدا</summary>
    public void SetAdoNet(long? ms, string? error)
    {
        _adoNetMs = ms;
        _adoNetError = error;
        RaiseChanged(nameof(AdoNetMs), nameof(AdoNetDisplay), nameof(DALHelperOverheadMs), nameof(DapperOverheadMs), nameof(Fastest));
    }

    /// <summary>يسجل نتيجة استدعاء داتاهيلبر لهذا السيناريو نجاحا (ms غير فارغة) أو فشلا (error غير فارغة) الاثنان معا لا يمررا أبدا</summary>
    public void SetDALHelper(long? ms, string? error)
    {
        _dalHelperMs = ms;
        _dalHelperError = error;
        RaiseChanged(nameof(DALHelperMs), nameof(DALHelperDisplay), nameof(DALHelperOverheadMs), nameof(Fastest));
    }

    /// <summary>يسجل نتيجة استدعاء دابر لهذا السيناريو نجاحا (ms غير فارغة) أو فشلا (error غير فارغة) الاثنان معا لا يمررا أبدا</summary>
    public void SetDapper(long? ms, string? error)
    {
        _dapperMs = ms;
        _dapperError = error;
        RaiseChanged(nameof(DapperMs), nameof(DapperDisplay), nameof(DapperOverheadMs), nameof(Fastest));
    }

    /// <summary>الفرق بين داتاهيلبر وخط الأساس ADO.NET الخام موجب يعني داتاهيلبر أبطأ بهذا المقدار فارغ إن فشل أي منهما</summary>
    public long? DALHelperOverheadMs => DALHelperMs is not null && AdoNetMs is not null ? DALHelperMs - AdoNetMs : null;

    /// <summary>الفرق بين دابر وخط الأساس ADO.NET الخام موجب يعني دابر أبطأ بهذا المقدار فارغ إن فشل أي منهما</summary>
    public long? DapperOverheadMs => DapperMs is not null && AdoNetMs is not null ? DapperMs - AdoNetMs : null;

    public string Fastest
    {
        get
        {
            var candidates = new (string Name, long? Ms)[] { ("ADO.NET", AdoNetMs), ("DALHelper", DALHelperMs), ("Dapper", DapperMs) }
                .Where(c => c.Ms is not null)
                .ToList();

            if (candidates.Count == 0) return "-";

            var min = candidates.Min(c => c.Ms!.Value);
            var winners = candidates.Where(c => c.Ms == min).Select(c => c.Name);
            return string.Join(" = ", winners);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private static string FormatCell(long? ms, string? error)
    {
        if (error is not null) return $"فشل: {Truncate(error, 60)}";
        return ms is not null ? ms.Value.ToString("N0") : "-";
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength] + "...";

    private void RaiseChanged(params string[] changedPropertyNames)
    {
        foreach (var name in changedPropertyNames)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
