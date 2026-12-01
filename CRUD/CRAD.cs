using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DBHelper
{
    #region =============================( الواجهة الثابتة للتوافق العكسي )=============================

    public static class CRUD
    {
        private static sCRUD? __service;
        private static readonly Lock __lock = new();

        public static void Configure(sCRUD service)
        {
            lock (__lock) __service = service ?? throw new ArgumentNullException(nameof(service));
        }

        public static void Configure(string connectionString, IErrorLogger? logger = null)
        {
            var sinkDir = Path.Combine(AppContext.BaseDirectory, "Logs");
            logger ??= new sCompositeLogger(
                new sConsoleLogSink(enLogLevel.Warning),
                new sFileLogSink(sinkDir, enLogLevel.Warning));

            var provider = new sStaticConnectionStringProvider(connectionString);
            var retry = new sDefaultRetryPolicy(logger);
            var builder = new sSqlQueryBuilder();
            var exec = new sSqlExecutor(provider, retry, logger);
            Configure(new sCRUD(exec, builder));
        }

        private static sCRUD __Service
            => __service ?? throw new InvalidOperationException("CRUD.Configure(...) يجب استدعاؤه قبل الاستخدام.");

        private static dtoSqlRequest __Req(string q, SqlParams? p, CommandType t, byte a, ushort d)
            => new(q, p, t, a, d);

        #region ------------------( الإضافة )------------------

        public static Task<(bool success, int? data)> AddAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.AddAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( القيمة القياسية )------------------

        public static Task<(bool success, T? data)> GetScalarValueAsync<T>(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetScalarValueAsync<T>(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( عمود واحد )------------------

        public static Task<(bool success, List<T>? data)> GetColumnValuesAsync<T>(
            string query, string columnName, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetColumnValuesAsync<T>(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), columnName);

        #endregion

        #region ------------------( قراءة عنصر واحد )------------------

        /// <summary>مع مابر</summary>
        public static Task<(bool success, T? data)> GetAsync<T>(
            string query, Func<SqlDataReader, T> mapper, SqlParams? sqlParams,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), mapper);

        /// <summary>بدون مابر</summary>
        public static Task<(bool success, T? data)> GetOneAsync<T>(
            string query, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAsync<T>(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, T? data)> GetByColumnValueAsync<T>(
            string query, Func<SqlDataReader, T> mapper, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetByColumnValueAsync(query, mapper, columnName, columnValue, type);

        public static Task<(bool success, T? data)> GetOneByColumnValueAsync<T>(
            string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetByColumnValueAsync<T>(query, columnName, columnValue, type);

        #endregion

        #region ------------------( قاموس )------------------

        public static Task<(bool success, Dictionary<TKey, TValue>? data)> GetDictionaryAsync<TKey, TValue>(
            string query, Func<SqlDataReader, TKey> keyMapper, Func<SqlDataReader, TValue> valueMapper,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where TKey : notnull where TValue : class
            => __Service.GetDictionaryAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                keyMapper, valueMapper);

        #endregion

        #region ------------------( القوائم والجداول )------------------

        /// <summary>مع مابر</summary>
        public static Task<(bool success, List<T>? data)> GetAllAsListAsync<T>(
            string query, Func<SqlDataReader, T> mapper, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAllAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), mapper);

        /// <summary>بدون مابر</summary>
        public static Task<(bool success, List<T>? data)> GetAllAsync<T>(
            string query, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAllAsync<T>(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, DataTable? data)> GetAllAsDataTableAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetDataTableAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, Dictionary<string, DataTable>? data)> GetTablesAsync(
            string query, List<string> tablesName, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetTablesAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), tablesName);

        #endregion

        #region ------------------( التحديث والحذف )------------------

        public static Task<(bool success, bool? data)> UpdateAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.UpdateAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, bool? data)> DeleteAsync(
            string query, string columnName, object columnValue,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.DeleteAsync(query, columnName, columnValue, userColumnName, userId, type);

        public static Task<(bool success, bool? data)> DeleteAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.DeleteAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( الوجود )------------------

        public static Task<(bool success, bool? data)> IsExistAsync(
            string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.IsExistAsync(query, columnName, columnValue, type);

        public static Task<(bool success, bool? data)> IsExistAsync(
            string query, SqlParams sqlParams, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.IsExistAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, bool? data)> IsExistTypedAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.IsExistAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( المعاملة )------------------

        public static Task<(bool success, bool? data)> ExecuteBatchOperationsAsync(
            List<(string query, SqlParams sqlParams, CommandType type)> commands)
        {
            ArgumentNullException.ThrowIfNull(commands);
            var reqs = commands.Select(c => new dtoSqlRequest(c.query, c.sqlParams, c.type)).ToArray();
            return __Service.ExecuteBatchOperationsAsync(reqs);
        }

        #endregion

        #region ------------------( الدفعي )------------------

        public static Task<(bool success, bool? data)> AddRecordsAsync(
            string query, string tableName, List<Dictionary<string, object>> records,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.AddRecordsAsync(query, tableName, records, userColumnName, userId, type);

        public static Task<(bool success, bool? data)> UpdateRecordsAsync(
            string query, string tableName, string columnName, List<int> ids,
            Dictionary<string, object> updateValues, string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.UpdateRecordsAsync(query, tableName, columnName, ids, updateValues, userColumnName, userId, type);

        public static Task<(bool success, bool? data)> DeleteRecordsByIdsAsync(
            string query, string tableName, string columnName, List<int> ids,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.Text,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.DeleteRecordsByIdsAsync(query, tableName, columnName, ids, userColumnName, userId, type);

        #endregion

        #region ------------------( النتائج المتعددة )------------------

        public static Task<(bool success, List<T1>? a, List<T2>? b)>
            GetListsAsync<T1, T2>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2);

        public static Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c)>
            GetListsAsync<T1, T2, T3>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class where T3 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2, m3);

        public static Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d)>
            GetListsAsync<T1, T2, T3, T4>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class where T3 : class where T4 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2, m3, m4);

        public static Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d, List<T5>? e)>
            GetListsAsync<T1, T2, T3, T4, T5>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4, Func<SqlDataReader, T5> m5,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class where T3 : class where T4 : class where T5 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2, m3, m4, m5);

        #endregion

        #region ------------------( شجرة الأب والأبناء )------------------

        /// <summary>مع مابرز</summary>
        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            string query,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild> childMapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, childMapper, parentKeySelector, childForeignKeySelector, ct);

        /// <summary>بدون مابرز — يستخدم [GenerateMappersFor]</summary>
        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, childForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 2 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            string query,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 3 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            string query,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper, child3Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 4 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            string query,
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
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 5 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            string query,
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
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper, child5Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 2 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 3 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 4 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 5 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            Func<TChild5, object?> child5ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);

        #endregion
    }

    #endregion
}
