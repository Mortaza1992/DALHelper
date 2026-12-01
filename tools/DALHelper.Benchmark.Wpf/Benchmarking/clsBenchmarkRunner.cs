using System.Diagnostics;
using DALHelper.Benchmark.Wpf.Repositories;

namespace DALHelper.Benchmark.Wpf.Benchmarking;

/// <summary>
/// يشغل السيناريوهات الستة بعدد تكرارات محدد لكل من ADO.NET الخام وداتاهيلبر ودابر ويقيس المدة الكلية لكل سيناريو بالستوب واتش
/// </summary>
/// <remarks>
/// كل استدعاء (سيناريو واحد لطرف واحد) معزول بمحاولة والتقاط خاص به تماما فشل استدعاء واحد فقط
/// (مثلا انتهاء مهلة أمر SqlClient الداخلي بأحد سيناريوهات القائمة الثقيلة تحت ضغط آلاف الاستدعاءات المتتالية)
/// يسجل كخطا لهذا السيناريو ولذلك الطرف تحديدا فقط عبر clsBenchmarkResult.SetXxx(ms: null, error: ...)
/// ولا يوقف تشغيل أي سيناريو تالٍ ولا أي طرف تالٍ إطلاقا كان الإصدار السابق من هذا الملف يمرر الاستثناء
/// كما هو للمستدعي فيوقف كل شي بعده بما فيه أطراف لم تشغل بعد أصلا وهذا بالضبط ما كان يظهر وكأن
/// داتاهيلبر أو دابر لم يجلبا بيانات إطلاقا لسيناريوهي القائمة الأخيرين رغم أن السبب الحقيقي كان فشل
/// سيناريو سابق يوقف كل ما بعده فقط لا عطلا فعليا بهما
/// الإلغاء الحقيقي بضغطة زر المستخدم فقط ينتشر كما هو ليوقف التشغيل كله فعلا وهذا مقصود ومختلف عن أي فشل آخر
/// ADO.NET الخام هو خط الأساس النظري الأسرع الممكن دائما لذلك تشغل سيناريوهاته أولا قبل داتاهيلبر ودابر بكل استدعاء RunAsync حتى يظهر بأعلى الشبكة كمرجع مباشرة
/// uiThread هو IProgress&lt;Action&gt; يمرره المستدعي ليعيد أي تحديث لخصائص نتائج مربوطة بالواجهة لخيط الواجهة نفسه فهذا الكلاس يعمل بالكامل على خيط خلفي عبر Task.Run والتعديل المباشر على خاصية مربوطة بشبكة WPF من خيط آخر يرمي استثناء عادة IProgress نفسه يتكفل بإعادة الاستدعاء لخيط الواجهة تلقائيا لأنه يلتقط SynchronizationContext وقت إنشائه لا وقت الاستدعاء
/// </remarks>
public sealed class clsBenchmarkRunner
{
    private readonly clsAdoNetBenchmarkRepository _adoNetRepo;
    private readonly clsBenchmarkRepository _dalHelperRepo;
    private readonly clsDapperBenchmarkRepository _dapperRepo;
    private readonly int _iterations;

    public clsBenchmarkRunner(clsAdoNetBenchmarkRepository adoNetRepo, clsBenchmarkRepository dalHelperRepo, clsDapperBenchmarkRepository dapperRepo, int iterations)
    {
        _adoNetRepo = adoNetRepo;
        _dalHelperRepo = dalHelperRepo;
        _dapperRepo = dapperRepo;
        _iterations = iterations;
    }

    /// <summary>
    /// يبني صفوف النتائج الفارغة بأسماء السيناريوهات الستة فقط
    /// يستدعيها المستدعي قبل بدء التشغيل ويربط الواجهة بهذه النسخ بالذات ثم يمررها لـ RunAsync
    /// حتى تتحدث الواجهة تدريجيا مباشرة عبر INotifyPropertyChanged كل سيناريو ينتهي دون انتظار الكل
    /// </summary>
    public static List<clsBenchmarkResult> CreateEmptyResults() =>
    [
        new() { ScenarioName = "سكالار - عدد الأبناء" },
        new() { ScenarioName = "صف واحد بسيط" },
        new() { ScenarioName = "هرمية جد واحد - جوين" },
        new() { ScenarioName = "هرمية جد واحد - نكست ريزلت" },
        new() { ScenarioName = "قائمة كل العائلات - جوين" },
        new() { ScenarioName = "قائمة كل العائلات - نكست ريزلت" }
    ];

    public async Task<List<clsBenchmarkResult>> RunAsync(
        List<clsBenchmarkResult> results,
        bool runAdoNet,
        bool runDALHelper,
        bool runDapper,
        IProgress<string>? progress,
        IProgress<Action> uiThread,
        CancellationToken cancellationToken = default)
    {
        // مفتاح جد وأب صالحان فعليا بقاعدة البيانات مطلوبان قبل تشغيل السيناريوهات المصفاة بمفتاح محدد
        var (sampleGrandParentId, sampleParentId) = await ResolveSampleKeysAsync(cancellationToken).ConfigureAwait(false);

        if (runAdoNet)
        {
            await RunScenarioAsync(results, 0, (r, ms, err) => r.SetAdoNet(ms, err), () => _adoNetRepo.GetChildrenCountAsync(), progress, "ADO.NET: سكالار", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 1, (r, ms, err) => r.SetAdoNet(ms, err), () => _adoNetRepo.GetParentByIdAsync(sampleParentId), progress, "ADO.NET: صف واحد", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 2, (r, ms, err) => r.SetAdoNet(ms, err), () => _adoNetRepo.GetFamilyByIdViaJoinAsync(sampleGrandParentId), progress, "ADO.NET: هرمية عبر جوين", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 3, (r, ms, err) => r.SetAdoNet(ms, err), () => _adoNetRepo.GetFamilyByIdViaNextResultAsync(sampleGrandParentId), progress, "ADO.NET: هرمية عبر نكست ريزلت", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 4, (r, ms, err) => r.SetAdoNet(ms, err), () => _adoNetRepo.GetAllFamiliesViaJoinAsync(), progress, "ADO.NET: قائمة عبر جوين", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 5, (r, ms, err) => r.SetAdoNet(ms, err), () => _adoNetRepo.GetAllFamiliesViaNextResultAsync(), progress, "ADO.NET: قائمة عبر نكست ريزلت", uiThread, cancellationToken).ConfigureAwait(false);
        }

        if (runDALHelper)
        {
            await RunScenarioAsync(results, 0, (r, ms, err) => r.SetDALHelper(ms, err), () => _dalHelperRepo.GetChildrenCountAsync(cancellationToken), progress, "داتاهيلبر: سكالار", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 1, (r, ms, err) => r.SetDALHelper(ms, err), () => _dalHelperRepo.GetParentByIdAsync(sampleParentId, cancellationToken), progress, "داتاهيلبر: صف واحد", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 2, (r, ms, err) => r.SetDALHelper(ms, err), () => _dalHelperRepo.GetFamilyByIdViaJoinAsync(sampleGrandParentId, cancellationToken), progress, "داتاهيلبر: هرمية عبر جوين", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 3, (r, ms, err) => r.SetDALHelper(ms, err), () => _dalHelperRepo.GetFamilyByIdViaNextResultAsync(sampleGrandParentId, cancellationToken), progress, "داتاهيلبر: هرمية عبر نكست ريزلت", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 4, (r, ms, err) => r.SetDALHelper(ms, err), () => _dalHelperRepo.GetAllFamiliesViaJoinAsync(cancellationToken), progress, "داتاهيلبر: قائمة عبر جوين", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 5, (r, ms, err) => r.SetDALHelper(ms, err), () => _dalHelperRepo.GetAllFamiliesViaNextResultAsync(cancellationToken), progress, "داتاهيلبر: قائمة عبر نكست ريزلت", uiThread, cancellationToken).ConfigureAwait(false);
        }

        if (runDapper)
        {
            await RunScenarioAsync(results, 0, (r, ms, err) => r.SetDapper(ms, err), () => _dapperRepo.GetChildrenCountAsync(), progress, "دابر: سكالار", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 1, (r, ms, err) => r.SetDapper(ms, err), () => _dapperRepo.GetParentByIdAsync(sampleParentId), progress, "دابر: صف واحد", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 2, (r, ms, err) => r.SetDapper(ms, err), () => _dapperRepo.GetFamilyByIdViaJoinAsync(sampleGrandParentId), progress, "دابر: هرمية عبر جوين", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 3, (r, ms, err) => r.SetDapper(ms, err), () => _dapperRepo.GetFamilyByIdViaNextResultAsync(sampleGrandParentId), progress, "دابر: هرمية عبر نكست ريزلت", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 4, (r, ms, err) => r.SetDapper(ms, err), () => _dapperRepo.GetAllFamiliesViaJoinAsync(), progress, "دابر: قائمة عبر جوين", uiThread, cancellationToken).ConfigureAwait(false);
            await RunScenarioAsync(results, 5, (r, ms, err) => r.SetDapper(ms, err), () => _dapperRepo.GetAllFamiliesViaNextResultAsync(), progress, "دابر: قائمة عبر نكست ريزلت", uiThread, cancellationToken).ConfigureAwait(false);
        }

        return results;
    }

    /// <summary>
    /// يشغل سيناريو واحدا لطرف واحد بعزل كامل عن بقية السيناريوهات والأطراف
    /// نجاح يسجل المدة فشل (غير الإلغاء الحقيقي بضغطة المستخدم) يسجل رسالة الخطا فقط لهذا الصندوق تحديدا ويستمر التشغيل بعده مباشرة
    /// </summary>
    private async Task RunScenarioAsync(
        List<clsBenchmarkResult> results,
        int scenarioIndex,
        Action<clsBenchmarkResult, long?, string?> setResult,
        Func<Task> action,
        IProgress<string>? progress,
        string statusLabel,
        IProgress<Action> uiThread,
        CancellationToken cancellationToken)
    {
        progress?.Report(statusLabel);

        try
        {
            var ms = await TimeAsync(action, cancellationToken).ConfigureAwait(false);
            uiThread.Report(() => setResult(results[scenarioIndex], ms, null));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // إلغاء حقيقي بضغطة زر المستخدم فعلا ينتشر كما هو ليوقف التشغيل كله وهذا مقصود ومختلف تماما عن أي فشل آخر
            throw;
        }
        catch (Exception ex)
        {
            uiThread.Report(() => setResult(results[scenarioIndex], null, ex.Message));
        }
    }

    private async Task<long> TimeAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        for (var i = 0; i < _iterations; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await action().ConfigureAwait(false);
        }

        stopwatch.Stop();
        return stopwatch.ElapsedMilliseconds;
    }

    /// <summary>يحل مفتاحي جد وأب صالحين فعليا عبر ADO.NET الخام مباشرة حتى يبقى هذا التحضير مستقلا تماما عن أي من الأطراف الثلاثة المقاسة</summary>
    private async Task<(int GrandParentId, int ParentId)> ResolveSampleKeysAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var families = await _adoNetRepo.GetAllFamiliesViaNextResultAsync().ConfigureAwait(false);

        if (families.Count == 0)
            throw new InvalidOperationException("لا توجد بيانات بقاعدة البيانات شغل سكربتي 01_CreateSchema.sql و 02_SeedData.sql أولا");

        var grandParent = families[0];

        if (grandParent.Parents.Count == 0)
            throw new InvalidOperationException("الجد الأول بلا أي أب تحقق من بيانات التعبئة");

        return (grandParent.GrandParentId, grandParent.Parents[0].ParentId);
    }
}
