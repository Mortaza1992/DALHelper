using System.Data;
using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>
/// منطق أدو نت مشترك لمنفذات الإنشاء والتحديث والحذف يفتح اتصال ويبني أمر بباراميتر مربوط وينفذه كل هذا يلف عبر كلسريزيلينتإكزكيوتور للريتراي والتسجيل وسلوك رمي أو إرجاع نتيجة فاشلة
/// كل منفذات المزود الأربعة هي أصناف فرعية خفيفة فوق هذا الكلاس بدون تكرار منطق أدو نت الفعلي خمس مرات
/// </summary>
/// <remarks>
/// يقبل نوع الأمر صراحة نوع الأمر افتراضيا إجراء مخزن CommandType.StoredProcedure وهو ما يرثه كل منفذ غير استعلامي عند كل مزود
/// كان هذا الأساس سابقا نصيا فقط بلا باراميتر نوع أمر ويوجد صنف فرعي ثاني منفصل لكل فعل يضيف الخيار المقبول لنوع الأمر لأن سكوليت كان المزود الوحيد بلا دعم للإجراءات المخزنة إطلاقا
/// بعد خروج سكوليت من المكتبة كليا لم يبق سبب لطبقتين فدمجتا هنا مباشرة
/// العملية الفعلية هنا ستراكت خاص NonQueryOperation ينفذ IDbOperation&lt;int&gt; بدل دالة مفوضة Func راجع ملاحظات IDbOperation للسبب الكامل
/// </remarks>
internal abstract class absNonQueryExecuterBase
{
    protected readonly clsExecuterDependencies Deps;

    protected absNonQueryExecuterBase(clsExecuterDependencies deps)
    {
        Deps = deps;
    }

    public Task<clsDbResult<int>> ExecuteAsync(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default) =>
        ExecuteCoreAsync(sql, parameters, commandType, cancellationToken);

    protected Task<clsDbResult<int>> ExecuteCoreAsync(
        string sql,
        object? parameters,
        CommandType commandType,
        CancellationToken cancellationToken)
    {
        var operation = new NonQueryOperation(Deps, sql, parameters, commandType, cancellationToken);

        return clsResilientExecutor.ExecuteAsync<NonQueryOperation, int>(
            operation,
            classifier: Deps.TransientErrorClassifier,
            retryOptions: Deps.RetryOptions,
            logger: Deps.Logger,
            executer: this,
            methodName: nameof(ExecuteAsync),
            entityType: null,
            cancellationToken: cancellationToken);
    }

    /// <summary>ستراكت العملية الفعلية غير الاستعلامية تلتقط فقط ما تحتاجه كحقول قيمية بلا أي تخصيص كومة عند بنائها</summary>
    private readonly struct NonQueryOperation : IDbOperation<int>
    {
        private readonly clsExecuterDependencies _deps;
        private readonly string _sql;
        private readonly object? _parameters;
        private readonly CommandType _commandType;
        private readonly CancellationToken _cancellationToken;

        public NonQueryOperation(clsExecuterDependencies deps, string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken)
        {
            _deps = deps;
            _sql = sql;
            _parameters = parameters;
            _commandType = commandType;
            _cancellationToken = cancellationToken;
        }

        public async Task<int> InvokeAsync()
        {
            await using var connection = _deps.ConnectionFactory.CreateConnection(_deps.ConnectionString);
            await connection.OpenAsync(_cancellationToken).ConfigureAwait(false);

            using var command = clsCommandBuilder.Create(connection, _sql, _parameters, _commandType, _deps.ParameterReader, _deps.ParameterBinder, _deps.ConnectionFactory);
            return await command.ExecuteNonQueryAsync(_cancellationToken).ConfigureAwait(false);
        }
    }
}
