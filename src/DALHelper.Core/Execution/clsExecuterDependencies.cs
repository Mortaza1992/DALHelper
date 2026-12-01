using Microsoft.Extensions.Logging;
using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>
/// كل ما تحتاجه دالة منشئ كلاس منفذ مجمع بباراميتر واحد بدل سبعة مصنع الاتصال وربط الباراميتر وقراءته ومصنف الخطا المؤقت تجهز عبر تهيئة موديول كل مزود بينما نص الاتصال وإعدادات إعادة المحاولة والمسجل تاتي من استدعاء منشئ داتاباسبروفايدر الذي أنشا هذه النسخة بالذات داخلي المستهلك لا يبني واحدا من هذه مباشرة أبدا
/// </summary>
internal sealed record clsExecuterDependencies(
    IDbConnectionFactory ConnectionFactory,
    IDbParameterBinder ParameterBinder,
    IDbParameterReader ParameterReader,
    ITransientErrorClassifier TransientErrorClassifier,
    string ConnectionString,
    clsRetryOptions RetryOptions,
    ILogger Logger);
