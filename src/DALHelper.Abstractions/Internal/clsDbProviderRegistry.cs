namespace DALHelper.Abstractions.Internal;

/// <summary>
/// سجل على مستوى العملية يربط نوع المزود بالتسجيل الذي يعرف كيف يبني منفذاته الأربعة وباني الباراميتر يعبا عبر تهيئة موديول كل تجميعة مزود
/// مجرد الإشارة لمشروع مزود معين من تطبيقك كافية حتى يصبح ذلك المزود متاحا وداتاهيلبر كور وداتاهيلبر أبستراكشنز لا يشيران لأي مزود مباشرة أبدا
/// </summary>
/// <remarks>
/// كان هذا السجل سابقا منفصلا عن clsStoredProcedureDbProviderRegistry القادر على الإجراءات المخزنة لأن سكوليت كان مزودا نصيا فقط بلا دعم لها إطلاقا
/// بعد خروج سكوليت من المكتبة كليا صار كل مزود مسجل حاليا يدعم الإجراءات المخزنة فعلا فلم يبق سبب لسجلين منفصلين فدمجا هنا بسجل واحد
/// </remarks>
internal static class clsDbProviderRegistry
{
    private static readonly Dictionary<enDbProviderType, clsDbProviderRegistration> Registrations = new();
    private static readonly object Gate = new();

    /// <summary>يستدعى فقط من كود تسجيل تهيئة الموديول الخاص بكل مزود</summary>
    public static void Register(enDbProviderType providerType, clsDbProviderRegistration registration)
    {
        lock (Gate)
        {
            Registrations[providerType] = registration;
        }
    }

    public static clsDbProviderRegistration Resolve(enDbProviderType providerType)
    {
        if (Registrations.TryGetValue(providerType, out var registration))
            return registration;

        throw new NotSupportedException(
            $"No provider implementation is registered for '{providerType}'. Add a " +
            $"project/package reference to DALHelper.Providers.{providerType} - its " +
            "module initializer registers itself the moment the assembly loads.");
    }

    public static bool IsRegistered(enDbProviderType providerType)
    {
        lock (Gate)
        {
            return Registrations.ContainsKey(providerType);
        }
    }
}
