using System.Data;
using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>أساس منفذ الإنشاء لكل مزود يقبل نوع الأمر صراحة نوع الأمر افتراضيا إجراء مخزن CommandType.StoredProcedure</summary>
/// <remarks>
/// كان يوجد سابقا صنف فرعي ثان منفصل هنا absStoredProcedureCreateExecuterBase يضيف الخيار المقبول لنوع الأمر لأن سكوليت كان المزود الوحيد بلا دعم للإجراءات المخزنة إطلاقا
/// بعد خروج سكوليت من المكتبة كليا لم يبق سبب لصنفين فحذف ذلك الصنف الفرعي فهذا الأساس وحده يكفي الآن
/// العملية الفعلية هنا ستراكت جينيريكي ReturnKeyOperation&lt;TKey&gt; ينفذ IDbOperation&lt;TKey&gt; بدل دالة مفوضة Func راجع ملاحظات IDbOperation للسبب الكامل
/// </remarks>
internal abstract class absCreateExecuterBase : absNonQueryExecuterBase, ICreateExecuter
{
    protected absCreateExecuterBase(clsExecuterDependencies deps) : base(deps)
    {
    }

    public Task<clsDbResult<TKey>> ExecuteAndReturnKeyAsync<TKey>(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default) =>
        ExecuteAndReturnKeyCoreAsync<TKey>(sql, parameters, commandType, cancellationToken);

    protected Task<clsDbResult<TKey>> ExecuteAndReturnKeyCoreAsync<TKey>(
        string sql,
        object? parameters,
        CommandType commandType,
        CancellationToken cancellationToken)
    {
        var operation = new ReturnKeyOperation<TKey>(Deps, sql, parameters, commandType, cancellationToken);

        return clsResilientExecutor.ExecuteAsync<ReturnKeyOperation<TKey>, TKey>(
            operation,
            classifier: Deps.TransientErrorClassifier,
            retryOptions: Deps.RetryOptions,
            logger: Deps.Logger,
            executer: this,
            methodName: nameof(ExecuteAndReturnKeyAsync),
            entityType: typeof(TKey),
            cancellationToken: cancellationToken);
    }

    /// <summary>ستراكت العملية الفعلية لإرجاع مفتاح مولد عبر سكالار الأمر</summary>
    private readonly struct ReturnKeyOperation<TKey> : IDbOperation<TKey>
    {
        private readonly clsExecuterDependencies _deps;
        private readonly string _sql;
        private readonly object? _parameters;
        private readonly CommandType _commandType;
        private readonly CancellationToken _cancellationToken;

        public ReturnKeyOperation(clsExecuterDependencies deps, string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken)
        {
            _deps = deps;
            _sql = sql;
            _parameters = parameters;
            _commandType = commandType;
            _cancellationToken = cancellationToken;
        }

        public async Task<TKey> InvokeAsync()
        {
            await using var connection = _deps.ConnectionFactory.CreateConnection(_deps.ConnectionString);
            await connection.OpenAsync(_cancellationToken).ConfigureAwait(false);

            using var command = clsCommandBuilder.Create(connection, _sql, _parameters, _commandType, _deps.ParameterReader, _deps.ParameterBinder, _deps.ConnectionFactory);
            var value = await command.ExecuteScalarAsync(_cancellationToken).ConfigureAwait(false);

            // لا مفتاح مولد فعليا مثل نص سول لم يضف جملة إرجاع القيمة المولدة أصلا القيمة الافتراضية أوضح من استثناء غامض هنا
            if (value is null || value is DBNull)
                return default!;

            return clsScalarConverter.Convert<TKey>(value);
        }
    }
}
