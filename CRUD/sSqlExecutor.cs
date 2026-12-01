using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace DBHelper
{
    #region =============================( sSqlExecutor )=============================

    internal sealed class sSqlExecutor(
        IConnectionStringProvider cs,
        IRetryPolicy retry,
        IErrorLogger logger,
        clsSqlExecutorOptions? opts = null) : ISqlExecutor
    {
        private readonly clsSqlExecutorOptions __opts = opts ?? new clsSqlExecutorOptions();

        public Task<(bool ok, T? data)> ExecuteScalarAsync<T>(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var value = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    return await cmd.ExecuteScalarAsync(token).ConfigureAwait(false);
                }, nameof(ExecuteScalarAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, __ConvertScalar<T>(value));
            }, ct);

        public Task<(bool ok, int? rows)> ExecuteNonQueryAsync(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var rows = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    return await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                }, nameof(ExecuteNonQueryAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, rows == -1 ? (int?)null : rows);
            }, ct);

        public Task<(bool ok, T? data)> ExecuteSingleAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default, SqlCredential? sqlCredential = null) where T : class
            => __SafeAsync(async c =>
            {
                var obj = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow, token).ConfigureAwait(false);
                    return await reader.ReadAsync(token).ConfigureAwait(false) ? mapper(reader) : null;
                }, nameof(ExecuteSingleAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, obj);
            }, ct);

        public Task<(bool ok, List<T>? data)> ExecuteReaderAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default, SqlCredential? sqlCredential = null) where T : class
            => __SafeAsync(async c =>
            {
                var list = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    return await __ReadSetAsync(reader, mapper, token).ConfigureAwait(false);
                }, nameof(ExecuteReaderAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<T>?)list);
            }, ct);

        public async Task<(bool ok, List<T>? data)> ExecuteColumnAsync<T>(dtoSqlRequest req, string columnName, CancellationToken ct = default, SqlCredential? sqlCredential = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
            var (ok, data) = await __SafeAsync<List<T>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    int ordinal = -1;
                    var values = new List<T>();
                    while (await reader.ReadAsync(token).ConfigureAwait(false))
                    {
                        if (ordinal < 0) ordinal = reader.GetOrdinal(columnName);
                        if (reader.IsDBNull(ordinal)) { values.Add(default!); continue; }
                        values.Add(__ConvertScalarRequired<T>(reader.GetValue(ordinal)));
                    }
                    return values;
                }, nameof(ExecuteColumnAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<T>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, Dictionary<TKey, TValue>? data)> ExecuteDictionaryAsync<TKey, TValue>(
            dtoSqlRequest req, Func<SqlDataReader, TKey> keyMapper, Func<SqlDataReader, TValue> valueMapper,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where TKey : notnull where TValue : class
        {
            ArgumentNullException.ThrowIfNull(keyMapper);
            ArgumentNullException.ThrowIfNull(valueMapper);
            var (ok, data) = await __SafeAsync<Dictionary<TKey, TValue>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var dict = new Dictionary<TKey, TValue>();
                    while (await reader.ReadAsync(token).ConfigureAwait(false)) dict[keyMapper(reader)] = valueMapper(reader);
                    return dict;
                }, nameof(ExecuteDictionaryAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (Dictionary<TKey, TValue>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public Task<(bool ok, DataTable? data)> ExecuteDataTableAsync(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var dt = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    return await __FillAsync(reader, "Table", token).ConfigureAwait(false);
                }, nameof(ExecuteDataTableAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (DataTable?)dt);
            }, ct);

        public Task<(bool ok, Dictionary<string, DataTable>? data)> ExecuteTablesByNameAsync(dtoSqlRequest req, IReadOnlyList<string> tableNames, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var dict = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var result = new Dictionary<string, DataTable>();
                    int idx = 0;
                    do
                    {
                        var name = idx < tableNames.Count ? tableNames[idx] : $"Table{idx}";
                        idx++;
                        result[name] = await __FillAsync(reader, name, token).ConfigureAwait(false);
                    } while (await reader.NextResultAsync(token).ConfigureAwait(false));
                    return result;
                }, nameof(ExecuteTablesByNameAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (Dictionary<string, DataTable>?)dict);
            }, ct);

        public Task<(bool ok, bool? success)> ExecuteTransactionAsync(IReadOnlyList<dtoSqlRequest> commands, CancellationToken ct = default, SqlCredential? sqlCredential = null)
        {
            if (commands.Count == 0) return Task.FromResult<(bool, bool?)>((true, true));
            var first = commands[0];
            var maxAttempts = first.RetryAttempts;
            var retryDelayMs = first.RetryDelayMs;

            return __SafeAsync(async c =>
            {
                var ok = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(token).ConfigureAwait(false);
                    await using (var xa = new SqlCommand("SET XACT_ABORT ON;", conn, tx))
                        await xa.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                    try
                    {
                        foreach (var r in commands)
                        {
                            await using var cmd = __Prepare(conn, r, tx);
                            await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                        }
                        await tx.CommitAsync(token).ConfigureAwait(false);
                        return true;
                    }
                    catch
                    {
                        try { await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                        throw;
                    }
                }, nameof(ExecuteTransactionAsync), maxAttempts, retryDelayMs, c).ConfigureAwait(false);
                return (true, (bool?)ok);
            }, ct);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b)> ExecuteResultsAsync<T1, T2>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    return (a, b);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c)> ExecuteResultsAsync<T1, T2, T3>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?, List<T3>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    List<T3>? c3 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m3, token).ConfigureAwait(false) : [];
                    return (a, b, c3);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2, data.Item3);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d)> ExecuteResultsAsync<T1, T2, T3, T4>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class where T4 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?, List<T3>?, List<T4>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    List<T3>? c3 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m3, token).ConfigureAwait(false) : [];
                    List<T4>? d = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m4, token).ConfigureAwait(false) : [];
                    return (a, b, c3, d);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2, data.Item3, data.Item4);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d, List<T5>? e)> ExecuteResultsAsync<T1, T2, T3, T4, T5>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4, Func<SqlDataReader, T5> m5,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class where T4 : class where T5 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?, List<T3>?, List<T4>?, List<T5>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    List<T3>? c3 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m3, token).ConfigureAwait(false) : [];
                    List<T4>? d = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m4, token).ConfigureAwait(false) : [];
                    List<T5>? e5 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m5, token).ConfigureAwait(false) : [];
                    return (a, b, c3, d, e5);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2, data.Item3, data.Item4, data.Item5);
        }

        // ============ Tree overloads (1/2/3/4/5 children) ============

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild> childMapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(childMapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(childForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild>()
                ?? throw new InvalidOperationException(
                    $"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild).Name}. " +
                    $"أضف خاصية ICollection<{typeof(TChild).Name}> في {typeof(TParent).Name} وأعد البناء.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, childMapper, childForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>()
                ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>()
                ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(child3Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child3ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");
            var a3 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild3>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild3).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child3Mapper, child3ForeignKeySelector, a3, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<SqlDataReader, TChild4> child4Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(child3Mapper);
            ArgumentNullException.ThrowIfNull(child4Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child3ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child4ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");
            var a3 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild3>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild3).Name}.");
            var a4 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild4>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild4).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child3Mapper, child3ForeignKeySelector, a3, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child4Mapper, child4ForeignKeySelector, a4, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<SqlDataReader, TChild4> child4Mapper,
            Func<SqlDataReader, TChild5> child5Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            Func<TChild5, object?> child5ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(child3Mapper);
            ArgumentNullException.ThrowIfNull(child4Mapper);
            ArgumentNullException.ThrowIfNull(child5Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child3ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child4ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child5ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");
            var a3 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild3>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild3).Name}.");
            var a4 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild4>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild4).Name}.");
            var a5 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild5>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild5).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child3Mapper, child3ForeignKeySelector, a3, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child4Mapper, child4ForeignKeySelector, a4, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child5Mapper, child5ForeignKeySelector, a5, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        // ============ Helpers ============

        private static async Task __AttachChildrenAsync<TParent, TChild>(
            SqlDataReader reader, Func<SqlDataReader, TChild> childMapper, Func<TChild, object?> fkSelector,
            Action<TParent, TChild> attachAction, Dictionary<object, TParent> parentsByKey, CancellationToken token)
            where TParent : class where TChild : class
        {
            var children = await __ReadSetAsync(reader, childMapper, token).ConfigureAwait(false);
            foreach (var child in children)
            {
                var fk = fkSelector(child);
                if (fk is null) continue;
                if (parentsByKey.TryGetValue(fk, out var parent)) attachAction(parent, child);
            }
        }

        private SqlCommand __Prepare(SqlConnection conn, dtoSqlRequest req, SqlTransaction? tx = null)
        {
            var cmd = new SqlCommand(req.Query, conn) { CommandType = req.Type, CommandTimeout = __opts.CommandTimeoutSeconds, Transaction = tx };
            if (req.Parameters is { Count: > 0 }) cmd.Parameters.AddRange(req.Parameters.ToArray());
            return cmd;
        }

        private static async Task<List<T>> __ReadSetAsync<T>(SqlDataReader r, Func<SqlDataReader, T> mapper, CancellationToken ct) where T : class
        {
            var list = new List<T>();
            while (await r.ReadAsync(ct).ConfigureAwait(false)) { var o = mapper(r); if (o != null) list.Add(o); }
            return list;
        }

        private static async Task<DataTable> __FillAsync(SqlDataReader reader, string name, CancellationToken ct)
        {
            var dt = new DataTable(name);
            for (int i = 0; i < reader.FieldCount; i++) dt.Columns.Add(reader.GetName(i), reader.GetFieldType(i));
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var row = dt.NewRow();
                for (int i = 0; i < reader.FieldCount; i++) row[i] = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
                dt.Rows.Add(row);
            }
            return dt;
        }

        private async Task<(bool, T)> __SafeAsync<T>(Func<CancellationToken, Task<(bool ok, T data)>> op, CancellationToken ct)
        {
            try { return await op(ct).ConfigureAwait(false); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                logger.Log("SqlExecutor", "ExecutionFailed", ex.Message, ex);
                if (__opts.RethrowInDebug) throw;
                return (false, default!);
            }
        }

        private static T? __ConvertScalar<T>(object? value)
        {
            if (value is null || value is DBNull) return default;
            if (value is T t) return t;
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            if (target == typeof(Guid)) return (T)(object)Guid.Parse(value.ToString()!);
            if (target.IsEnum) return (T)Enum.ToObject(target, value);
#if NET6_0_OR_GREATER
            if (target == typeof(DateOnly)) return (T)(object)DateOnly.FromDateTime(Convert.ToDateTime(value));
            if (target == typeof(TimeOnly))
                return value is TimeSpan ts ? (T)(object)TimeOnly.FromTimeSpan(ts) : (T)(object)TimeOnly.FromDateTime(Convert.ToDateTime(value));
#endif
            return (T)Convert.ChangeType(value, target);
        }

        private static T __ConvertScalarRequired<T>(object? value)
        {
            if (value is null || value is DBNull) return default!;
            if (value is T t) return t;
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            if (target == typeof(Guid)) return (T)(object)Guid.Parse(value.ToString()!);
            if (target.IsEnum) return (T)Enum.ToObject(target, value);
#if NET6_0_OR_GREATER
            if (target == typeof(DateOnly)) return (T)(object)DateOnly.FromDateTime(Convert.ToDateTime(value));
            if (target == typeof(TimeOnly))
                return value is TimeSpan ts ? (T)(object)TimeOnly.FromTimeSpan(ts) : (T)(object)TimeOnly.FromDateTime(Convert.ToDateTime(value));
#endif
            return (T)Convert.ChangeType(value, target);
        }
    }

    #endregion
}
