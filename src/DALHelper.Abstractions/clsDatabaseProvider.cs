using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using DALHelper.Abstractions.Internal;

namespace DALHelper.Abstractions;

/// <summary>
/// المصنع الرئيسي ونقطة الدخول الوحيدة التي يستهلك عبرها المستهلك أيا من المزودين الأربعة الأعضاء بتعداد enDbProviderType
/// يحل منفذاته الأربعة تلقائيا من سجل المزودين بمجرد تحميل تجميعة المزود المطلوبة بمشروع المستهلك
/// دون أي إشارة مباشرة من هنا لأي مزود بعينه
/// </summary>
/// <remarks>
/// هذا الكلاس هو العميل بمبدأ المصنع المجرد بينما clsDbProviderRegistration هو المصنع الفعلي و clsDbProviderRegistry هو مكان ربط نوع المزود بمصنعه
/// منفذاته الأربعة تقبل نوع الأمر صراحة بكل دالة وتدعم الإجراءات المخزنة مباشرة فكل مزود مسجل حاليا يدعمها فعلا
/// كان يوجد سابقا صنف منفصل اسمه clsStoredProcedureDatabaseProvider يرث من هذا الكلاس ويضيف هذه القدرة فوقه فقط لأن سكوليت كان المزود الوحيد بلا دعم لها إطلاقا
/// بعد خروج سكوليت من المكتبة كليا لم يبق سبب لصنفين منفصلين فحذف ذلك الصنف ودمجت قدرته هنا مباشرة
/// </remarks>
public class clsDatabaseProvider
{
    #region ============================( إعداد نص الاتصال الساكن )============================

    /// <summary>نصوص الاتصال المهيأة سلفا عبر Configure مفتاحها نوع المزود</summary>
    private static readonly Dictionary<enDbProviderType, string> __configuredConnectionStrings = new();

    /// <summary>قفل بسيط يحمي القراءة والكتابة على السجل الساكن أعلاه</summary>
    private static readonly object __configurationGate = new();

    /// <summary>
    /// يسجل نص اتصال لنوع مزود معين مرة واحدة عند بدء التطبيق حتى يعمل المنشئ القصير
    /// new clsDatabaseProvider(providerType)
    /// بدون تمرير نص اتصال بكل استدعاء يفضل استخدام المنشئ الصريح مع حاوية حقن الاعتمادية الخاصة
    /// بتطبيقك بالتطبيقات الحقيقية وهذه الميثود موجودة فقط لدعم أسلوب الاستخدام البسيط بدون حقن اعتمادية
    /// </summary>
    /// <param name="providerType">نوع المزود المراد ضبط نص اتصاله</param>
    /// <param name="connectionString">نص الاتصال الفعلي لهذا المزود</param>
    public static void Configure(enDbProviderType providerType, string connectionString)
    {
        lock (__configurationGate)
        {
            __configuredConnectionStrings[providerType] = connectionString;
        }
    }

    /// <summary>يرجع نص الاتصال المهيأ سابقا لنوع المزود المعطى أو يرمي خطا واضحا إن لم يهيأ شي بعد</summary>
    /// <remarks>محمية وليست خاصة حتى يستفيد منها أي صنف مشتق مستقبلي بمنشئه القصير أيضا فهذا الكلاس غير sealed عمدا</remarks>
    protected static string _ResolveConfiguredConnectionString(enDbProviderType providerType)
    {
        lock (__configurationGate)
        {
            if (__configuredConnectionStrings.TryGetValue(providerType, out var connectionString))
                return connectionString;
        }

        throw new InvalidOperationException(
            $"No connection string has been configured for provider '{providerType}'. " +
            $"Either call clsDatabaseProvider.Configure(enDbProviderType.{providerType}, " +
            "\"<connection string>\") during start-up, or use the " +
            "clsDatabaseProvider(enDbProviderType, string) constructor to supply one explicitly.");
    }

    #endregion

    #region ============================( خصائص النسخة )============================

    /// <summary>نوع المزود الذي أنشئت به هذه النسخة</summary>
    public enDbProviderType ProviderType { get; }

    /// <summary>نص الاتصال الفعلي المستخدم بهذه النسخة بالذات من المزود</summary>
    public string ConnectionString { get; }

    /// <summary>منفذ الإنشاء الخاص بالمزود المحلول كان اسمها سابقا CreateExecuter</summary>
    public ICreateExecuter Creator { get; }

    /// <summary>منفذ القراءة الخاص بالمزود المحلول كان اسمها سابقا ReadExecuter</summary>
    public IReadExecuter Reader { get; }

    /// <summary>منفذ التحديث الخاص بالمزود المحلول كان اسمها سابقا UpdateExecuter</summary>
    public IUpdateExecuter Updater { get; }

    /// <summary>منفذ الحذف الخاص بالمزود المحلول كان اسمها سابقا DeleteExecuter</summary>
    public IDeleteExecuter Deleter { get; }

    /// <summary>
    /// دالة تنشئ باني باراميتر جديد مطابق لنوع المزود المحلول عند إنشاء هذه النسخة
    /// محفوظة من تسجيل clsDbProviderRegistry وليست الباني نفسه حتى تبنى نسخة جديدة بكل قراءة لخاصية Params
    /// </summary>
    private readonly Func<IParams> __paramsFactory;

    public IParams Params => __paramsFactory();

    #endregion

    #region ============================( المنشئات )============================

    /// <summary>يحل نص الاتصال من القيمة المهيأة سابقا عبر Configure لنفس نوع المزود</summary>
    public clsDatabaseProvider(enDbProviderType providerType, clsRetryOptions? retryOptions = null, ILogger? logger = null)
        : this(providerType, _ResolveConfiguredConnectionString(providerType), retryOptions, logger)
    {
    }

    /// <summary>ينشئ نسخة مزود بنص اتصال صريح دون الحاجة لاستدعاء Configure مسبقا</summary>
    /// <param name="providerType">نوع المزود المراد إنشاء منفذاته</param>
    /// <param name="connectionString">نص اتصال هذا المزود</param>
    /// <param name="retryOptions">سياسة إعادة المحاولة لهذه النسخة الافتراضي سياسة المكتبة العامة</param>
    /// <param name="logger">مسجل اختياري الافتراضي مسجل فارغ لا يفعل شي</param>
    public clsDatabaseProvider(enDbProviderType providerType, string connectionString, clsRetryOptions? retryOptions = null, ILogger? logger = null)
    {
        // التحقق المبكر من نص اتصال فارغ أفضل من فشل غامض لاحقا عند فتح الاتصال الفعلي
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string must not be empty.", nameof(connectionString));

        ProviderType = providerType;
        ConnectionString = connectionString;

        var effectiveRetryOptions = retryOptions ?? clsRetryOptions.Default;
        var effectiveLogger = logger ?? NullLogger.Instance;

        // يحل تسجيل المزود المطابق لنوعه من سجل المزودين المسجلين وقت تحميل تجميعات المزودين
        var registration = clsDbProviderRegistry.Resolve(providerType);
        Creator = registration.CreateExecuterFactory(connectionString, effectiveRetryOptions, effectiveLogger);
        Reader = registration.ReadExecuterFactory(connectionString, effectiveRetryOptions, effectiveLogger);
        Updater = registration.UpdateExecuterFactory(connectionString, effectiveRetryOptions, effectiveLogger);
        Deleter = registration.DeleteExecuterFactory(connectionString, effectiveRetryOptions, effectiveLogger);
        __paramsFactory = registration.ParamsFactory;
    }

    #endregion
}
