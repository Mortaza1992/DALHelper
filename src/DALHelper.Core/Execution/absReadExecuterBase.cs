using System.Data;
using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>
/// منطق أدو نت مشترك للقراءة يحل الماپر المولد وقت الترجمة للنوع تي من سجل الماپر بضربة قاموس واحدة بدون انعكاس ثم يسلمه القارئ الحي مباشرة كل هذا يلف عبر منفذ إعادة المحاولة للريتراي والتسجيل ورمي أو إرجاع نتيجة فاشلة
/// يقبل نوع الأمر صراحة بكل دالة نوع الأمر افتراضيا إجراء مخزن CommandType.StoredProcedure
/// </summary>
/// <remarks>
/// كان هذا الأساس سابقا نصيا فقط بلا باراميتر نوع أمر ويوجد صنف فرعي ثان منفصل absStoredProcedureReadExecuterBase يضيف الخيار المقبول لنوع الأمر لأن سكوليت كان المزود الوحيد بلا دعم للإجراءات المخزنة إطلاقا
/// بعد خروج سكوليت من المكتبة كليا لم يبق سبب لطبقتين فدمجتا هنا مباشرة وحذف ذلك الصنف الفرعي
/// القارئ يمرر للماپر كـ DbDataReader مباشرة بلا أي غلاف IReader وسيط فتلك الواجهة حذفت كليا لأن DbDataReader نفسها أصلا القاعدة المشتركة لكل قارئ بكل مزودي أدو نت فالغلاف لم يكن يضيف أي تجريد حقيقي غير موجود أصلا فقط قفزة تفويض إضافية بكل قراءة عمود
/// كل عملية هنا ستراكت خاص ينفذ IDbOperation&lt;T&gt; بدل دالة مفوضة Func راجع ملاحظات IDbOperation للسبب الكامل
/// </remarks>
internal abstract class absReadExecuterBase : IReadExecuter
{
    protected readonly clsExecuterDependencies Deps;

    protected absReadExecuterBase(clsExecuterDependencies deps)
    {
        Deps = deps;
    }

    public Task<clsDbResult<T>> ExecuteSingleAsync<T>(string sql, object? parameters, CommandType commandType = CommandType.StoredProcedure, CancellationToken cancellationToken = default) =>
        ExecuteSingleCoreAsync<T>(sql, parameters, commandType, cancellationToken);

    public Task<clsDbResult<List<T>>> ExecuteListAsync<T>(string sql, object? parameters, CommandType commandType = CommandType.StoredProcedure, CancellationToken cancellationToken = default) =>
        ExecuteListCoreAsync<T>(sql, parameters, commandType, cancellationToken);

    public Task<clsDbResult<T>> ExecuteMultiResultSetAsync<T>(string sql, object? parameters, CommandType commandType = CommandType.StoredProcedure, CancellationToken cancellationToken = default) =>
        ExecuteMultiResultSetCoreAsync<T>(sql, parameters, commandType, cancellationToken);

    public Task<clsDbResult<List<T>>> ExecuteMultiResultSetListAsync<T>(string sql, object? parameters, CommandType commandType = CommandType.StoredProcedure, CancellationToken cancellationToken = default) =>
        ExecuteMultiResultSetListCoreAsync<T>(sql, parameters, commandType, cancellationToken);

    public Task<clsDbResult<TScalar>> ExecuteScalarAsync<TScalar>(string sql, object? parameters, CommandType commandType = CommandType.StoredProcedure, CancellationToken cancellationToken = default) =>
        ExecuteScalarCoreAsync<TScalar>(sql, parameters, commandType, cancellationToken);

    // ------------------------------------------------------------------
    // كل دالة Core تبني ستراكت العملية المناسب وتمررها لمنفذ إعادة المحاولة المشترك
    // ------------------------------------------------------------------

    protected Task<clsDbResult<T>> ExecuteSingleCoreAsync<T>(string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken) =>
        clsResilientExecutor.ExecuteAsync<SingleReadOperation<T>, T>(
            new SingleReadOperation<T>(Deps, sql, parameters, commandType, cancellationToken),
            classifier: Deps.TransientErrorClassifier, retryOptions: Deps.RetryOptions, logger: Deps.Logger,
            executer: this, methodName: nameof(ExecuteSingleAsync), entityType: typeof(T), cancellationToken: cancellationToken);

    protected Task<clsDbResult<List<T>>> ExecuteListCoreAsync<T>(string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken) =>
        clsResilientExecutor.ExecuteAsync<ListReadOperation<T>, List<T>>(
            new ListReadOperation<T>(Deps, sql, parameters, commandType, cancellationToken),
            classifier: Deps.TransientErrorClassifier, retryOptions: Deps.RetryOptions, logger: Deps.Logger,
            executer: this, methodName: nameof(ExecuteListAsync), entityType: typeof(T), cancellationToken: cancellationToken);

    protected Task<clsDbResult<T>> ExecuteMultiResultSetCoreAsync<T>(string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken) =>
        clsResilientExecutor.ExecuteAsync<MultiResultSetOperation<T>, T>(
            new MultiResultSetOperation<T>(Deps, sql, parameters, commandType, cancellationToken),
            classifier: Deps.TransientErrorClassifier, retryOptions: Deps.RetryOptions, logger: Deps.Logger,
            executer: this, methodName: nameof(ExecuteMultiResultSetAsync), entityType: typeof(T), cancellationToken: cancellationToken);

    protected Task<clsDbResult<List<T>>> ExecuteMultiResultSetListCoreAsync<T>(string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken) =>
        clsResilientExecutor.ExecuteAsync<MultiResultSetListOperation<T>, List<T>>(
            new MultiResultSetListOperation<T>(Deps, sql, parameters, commandType, cancellationToken),
            classifier: Deps.TransientErrorClassifier, retryOptions: Deps.RetryOptions, logger: Deps.Logger,
            executer: this, methodName: nameof(ExecuteMultiResultSetListAsync), entityType: typeof(T), cancellationToken: cancellationToken);

    protected Task<clsDbResult<TScalar>> ExecuteScalarCoreAsync<TScalar>(string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken) =>
        clsResilientExecutor.ExecuteAsync<ScalarOperation<TScalar>, TScalar>(
            new ScalarOperation<TScalar>(Deps, sql, parameters, commandType, cancellationToken),
            classifier: Deps.TransientErrorClassifier, retryOptions: Deps.RetryOptions, logger: Deps.Logger,
            executer: this, methodName: nameof(ExecuteScalarAsync), entityType: typeof(TScalar), cancellationToken: cancellationToken);

    // ------------------------------------------------------------------
    // ستراكتات العمليات الخمس كل واحد يفتح اتصاله الخاص وينفذ ثم يعيد إغلاقه فور انتهائه
    // ------------------------------------------------------------------

    private readonly struct SingleReadOperation<T> : IDbOperation<T>
    {
        private readonly clsExecuterDependencies _deps;
        private readonly string _sql;
        private readonly object? _parameters;
        private readonly CommandType _commandType;
        private readonly CancellationToken _cancellationToken;

        public SingleReadOperation(clsExecuterDependencies deps, string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken)
        {
            _deps = deps; _sql = sql; _parameters = parameters; _commandType = commandType; _cancellationToken = cancellationToken;
        }

        public async Task<T> InvokeAsync()
        {
            var mapper = clsMapperRegistry.GetRowMapper<T>();

            await using var connection = _deps.ConnectionFactory.CreateConnection(_deps.ConnectionString);
            await connection.OpenAsync(_cancellationToken).ConfigureAwait(false);
            using var command = clsCommandBuilder.Create(connection, _sql, _parameters, _commandType, _deps.ParameterReader, _deps.ParameterBinder, _deps.ConnectionFactory);
            await using var reader = await command.ExecuteReaderAsync(_cancellationToken).ConfigureAwait(false);

            // عدم وجود صف نجاح مشروع تبقى البيانات فارغة والنجاح صحيح وليس فشلا
            // علامة التعجب هنا فقط لإرضاء المترجم بخصوص الأنواع القيمية لا تغير من كون البيانات قابلة للفراغ فعلا
            return (await reader.ReadAsync(_cancellationToken).ConfigureAwait(false)
                ? mapper.MapSingle(reader)
                : default)!;
        }
    }

    private readonly struct ListReadOperation<T> : IDbOperation<List<T>>
    {
        private readonly clsExecuterDependencies _deps;
        private readonly string _sql;
        private readonly object? _parameters;
        private readonly CommandType _commandType;
        private readonly CancellationToken _cancellationToken;

        public ListReadOperation(clsExecuterDependencies deps, string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken)
        {
            _deps = deps; _sql = sql; _parameters = parameters; _commandType = commandType; _cancellationToken = cancellationToken;
        }

        public async Task<List<T>> InvokeAsync()
        {
            var mapper = clsMapperRegistry.GetRowMapper<T>();

            await using var connection = _deps.ConnectionFactory.CreateConnection(_deps.ConnectionString);
            await connection.OpenAsync(_cancellationToken).ConfigureAwait(false);
            using var command = clsCommandBuilder.Create(connection, _sql, _parameters, _commandType, _deps.ParameterReader, _deps.ParameterBinder, _deps.ConnectionFactory);
            await using var reader = await command.ExecuteReaderAsync(_cancellationToken).ConfigureAwait(false);

            return mapper.MapList(reader);
        }
    }

    private readonly struct MultiResultSetOperation<T> : IDbOperation<T>
    {
        private readonly clsExecuterDependencies _deps;
        private readonly string _sql;
        private readonly object? _parameters;
        private readonly CommandType _commandType;
        private readonly CancellationToken _cancellationToken;

        public MultiResultSetOperation(clsExecuterDependencies deps, string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken)
        {
            _deps = deps; _sql = sql; _parameters = parameters; _commandType = commandType; _cancellationToken = cancellationToken;
        }

        public async Task<T> InvokeAsync()
        {
            var mapper = clsMapperRegistry.GetMultiResultSetMapper<T>();

            await using var connection = _deps.ConnectionFactory.CreateConnection(_deps.ConnectionString);
            await connection.OpenAsync(_cancellationToken).ConfigureAwait(false);
            using var command = clsCommandBuilder.Create(connection, _sql, _parameters, _commandType, _deps.ParameterReader, _deps.ParameterBinder, _deps.ConnectionFactory);
            await using var reader = await command.ExecuteReaderAsync(_cancellationToken).ConfigureAwait(false);

            // نفس منطق علامة التعجب بالعملية السابقة
            return (await mapper.MapAsync(reader, _cancellationToken).ConfigureAwait(false))!;
        }
    }

    private readonly struct MultiResultSetListOperation<T> : IDbOperation<List<T>>
    {
        private readonly clsExecuterDependencies _deps;
        private readonly string _sql;
        private readonly object? _parameters;
        private readonly CommandType _commandType;
        private readonly CancellationToken _cancellationToken;

        public MultiResultSetListOperation(clsExecuterDependencies deps, string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken)
        {
            _deps = deps; _sql = sql; _parameters = parameters; _commandType = commandType; _cancellationToken = cancellationToken;
        }

        public async Task<List<T>> InvokeAsync()
        {
            var mapper = clsMapperRegistry.GetMultiResultSetMapper<T>();

            await using var connection = _deps.ConnectionFactory.CreateConnection(_deps.ConnectionString);
            await connection.OpenAsync(_cancellationToken).ConfigureAwait(false);
            using var command = clsCommandBuilder.Create(connection, _sql, _parameters, _commandType, _deps.ParameterReader, _deps.ParameterBinder, _deps.ConnectionFactory);
            await using var reader = await command.ExecuteReaderAsync(_cancellationToken).ConfigureAwait(false);

            return await mapper.MapManyAsync(reader, _cancellationToken).ConfigureAwait(false);
        }
    }

    private readonly struct ScalarOperation<TScalar> : IDbOperation<TScalar>
    {
        private readonly clsExecuterDependencies _deps;
        private readonly string _sql;
        private readonly object? _parameters;
        private readonly CommandType _commandType;
        private readonly CancellationToken _cancellationToken;

        public ScalarOperation(clsExecuterDependencies deps, string sql, object? parameters, CommandType commandType, CancellationToken cancellationToken)
        {
            _deps = deps; _sql = sql; _parameters = parameters; _commandType = commandType; _cancellationToken = cancellationToken;
        }

        public async Task<TScalar> InvokeAsync()
        {
            await using var connection = _deps.ConnectionFactory.CreateConnection(_deps.ConnectionString);
            await connection.OpenAsync(_cancellationToken).ConfigureAwait(false);
            using var command = clsCommandBuilder.Create(connection, _sql, _parameters, _commandType, _deps.ParameterReader, _deps.ParameterBinder, _deps.ConnectionFactory);

            var value = await command.ExecuteScalarAsync(_cancellationToken).ConfigureAwait(false);
            if (value is null || value is DBNull)
                return default!;

            return clsScalarConverter.Convert<TScalar>(value);
        }
    }
}
