using Microsoft.Extensions.Logging;
using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>
/// المكان الوحيد الذي ينفذ فيه سلوك التقاط كل عملية وإعادة المحاولة عند خطا مؤقت وتسجيل كل شي ثم رمي أو إرجاع نتيجة فاشلة حسب خيار الرمي عند الخطا
/// كل دالة كور بأي منفذ هي استدعاء رفيع لهذه الدالة تلف عملها الفعلي بأدو نت كدالة تفويض وهذا ما يضمن نفس السلوك تماما عبر كل أنواع المنفذات الأربعة وكل المزودين الأربعة بدل إعادة تنفيذه بعشرين مكان مختلف
/// </summary>
/// <remarks>
/// اسم العملية التشخيصي لا يُبنى كنص جاهز يمرره المستدعي بل من قطعه الخام
/// executer و methodName و entityType
/// وتُجمّع نصا واحدا فقط داخل مسار التحذير أو الفشل بالأسفل وهو المسار البارد الذي لا ينفذ إلا عند خطا فعلي
/// هذا يزيل تخصيص نص جديد (string interpolation) كان يحصل سابقا بكل استدعاء ناجح بلا أي فائدة فعلية له
/// executer يمرر كمرجع كائن لا كنوع فقط حتى يقرا اسم الصنف الفعلي GetType().Name وقت الحاجة فقط أيضا
/// methodName يمرر عبر nameof بموقع الاستدعاء وهو ثابت زمن ترجمة بلا أي تخصيص إطلاقا
/// TOperation قيد جينيريك بستراكت راجع IDbOperation للسبب الكامل بدل Func&lt;Task&lt;T&gt;&gt; التي كانت تخصص كلوجر بكل استدعاء ناجح أيضا
/// </remarks>
internal static class clsResilientExecutor
{
    public static async Task<clsDbResult<T>> ExecuteAsync<TOperation, T>(
        TOperation operation,
        ITransientErrorClassifier classifier,
        clsRetryOptions retryOptions,
        ILogger logger,
        object executer,
        string methodName,
        Type? entityType,
        CancellationToken cancellationToken)
        where TOperation : struct, IDbOperation<T>
    {
        var attempt = 0;

        while (true)
        {
            attempt++;

            try
            {
                var value = await operation.InvokeAsync().ConfigureAwait(false);
                return clsDbResult<T>.Ok(value);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // إلغاء متعمد ليس فشل قاعدة بيانات ينتشر كما تفعل بقية الدوال غير المتزامنة
                throw;
            }
            catch (Exception ex)
            {
                // من هنا فصاعدا المسار بارد فعلا خطا حقيقي حصل فتخصيص نص التشخيص هنا مقبول تماما
                var operationName = entityType is null
                    ? $"{executer.GetType().Name}.{methodName}"
                    : $"{executer.GetType().Name}.{methodName}<{entityType.Name}>";

                var isTransient = classifier.IsTransient(ex);
                var hasRetriesLeft = attempt <= retryOptions.MaxRetryAttempts;

                if (isTransient && hasRetriesLeft)
                {
                    var delay = retryOptions.ComputeDelay(attempt);

                    logger.LogWarning(
                        ex,
                        "{Operation}: transient error on attempt {Attempt} of {MaxAttempts}, retrying in {DelayMs}ms.",
                        operationName,
                        attempt,
                        retryOptions.MaxRetryAttempts + 1,
                        delay.TotalMilliseconds);

                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                var error = new clsDbOperationError(ex.Message, ex, isTransient, attempt, operationName);

                logger.LogError(
                    ex,
                    "{Operation} failed after {Attempts} attempt(s) - {Reason}.",
                    operationName,
                    attempt,
                    isTransient ? "transient, retries exhausted" : "non-transient");

                if (clsDbExecutionOptions.ThrowOnError)
                    throw new clsDbOperationException(error);

                return clsDbResult<T>.Fail(error);
            }
        }
    }
}
