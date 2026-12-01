using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DBHelper
{
    #region =============================( خدمة الكائنية )=============================

    /// <summary>خدمة CRUD — مع/بدون مابرز</summary>
    public sealed class sCRUD
    {
        private readonly ISqlExecutor __db;
        private readonly ISqlQueryBuilder __sql;

        public sCRUD(ISqlExecutor db, ISqlQueryBuilder sql)
        {
            __db = db;
            __sql = sql;
        }

        #region ------------------( الإضافة )------------------

        public async Task<(bool success, int? data)> AddAsync(dtoSqlRequest req, CancellationToken ct = default)
        {
            var (ok, value) = await __db.ExecuteScalarAsync<object>(req, ct).ConfigureAwait(false);
            if (!ok) return (false, null);
            if (value is null or DBNull) return (true, null);
            return (true, Convert.ToInt32(value));
        }

        #endregion

        #region ------------------( القيمة القياسية )------------------

        public Task<(bool success, T? data)> GetScalarValueAsync<T>(dtoSqlRequest req, CancellationToken ct = default)
            => __db.ExecuteScalarAsync<T>(req, ct);

        #endregion

        #region ------------------( عمود واحد )------------------

        public Task<(bool success, List<T>? data)> GetColumnValuesAsync<T>(dtoSqlRequest req, string columnName, CancellationToken ct = default)
            => __db.ExecuteColumnAsync<T>(req, columnName, ct);

        #endregion

        #region ------------------( قراءة عنصر واحد )------------------

        /// <summary>مع مابر</summary>
        public Task<(bool success, T? data)> GetAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default)
            where T : class
            => __db.ExecuteSingleAsync(req, mapper, ct);

        /// <summary>بدون مابر — يستخدم [GenerateMappersFor]</summary>
        public Task<(bool success, T? data)> GetAsync<T>(dtoSqlRequest req, CancellationToken ct = default)
            where T : class
        {
            var mapper = Runtime.__MapperRegistry.GetRequired<T>();
            return __db.ExecuteSingleAsync(req, mapper, ct);
        }

        public Task<(bool success, T? data)> GetByColumnValueAsync<T>(
            string query, Func<SqlDataReader, T> mapper, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
            where T : class
            => GetAsync(new dtoSqlRequest(query, new SqlParams().Add(columnName, columnValue), type), mapper, ct);

        public Task<(bool success, T? data)> GetByColumnValueAsync<T>(
            string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
            where T : class
            => GetAsync<T>(new dtoSqlRequest(query, new SqlParams().Add(columnName, columnValue), type), ct);

        #endregion

        #region ------------------( قاموس )------------------

        public Task<(bool success, Dictionary<TKey, TValue>? data)> GetDictionaryAsync<TKey, TValue>(
            dtoSqlRequest req, Func<SqlDataReader, TKey> keyMapper, Func<SqlDataReader, TValue> valueMapper,
            CancellationToken ct = default)
            where TKey : notnull where TValue : class
            => __db.ExecuteDictionaryAsync(req, keyMapper, valueMapper, ct);

        #endregion

        #region ------------------( القوائم والجداول )------------------

        /// <summary>مع مابر</summary>
        public Task<(bool success, List<T>? data)> GetAllAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default)
            where T : class
            => __db.ExecuteReaderAsync(req, mapper, ct);

        /// <summary>بدون مابر</summary>
        public Task<(bool success, List<T>? data)> GetAllAsync<T>(dtoSqlRequest req, CancellationToken ct = default)
            where T : class
        {
            var mapper = Runtime.__MapperRegistry.GetRequired<T>();
            return __db.ExecuteReaderAsync(req, mapper, ct);
        }

        public Task<(bool success, DataTable? data)> GetDataTableAsync(dtoSqlRequest req, CancellationToken ct = default)
            => __db.ExecuteDataTableAsync(req, ct);

        public Task<(bool success, Dictionary<string, DataTable>? data)> GetTablesAsync(dtoSqlRequest req, IReadOnlyList<string> tableNames, CancellationToken ct = default)
            => __db.ExecuteTablesByNameAsync(req, tableNames, ct);

        #endregion

        #region ------------------( التحديث والحذف )------------------

        public async Task<(bool success, bool? data)> UpdateAsync(dtoSqlRequest req, CancellationToken ct = default)
        {
            var (ok, rows) = await __db.ExecuteNonQueryAsync(req, ct).ConfigureAwait(false);
            if (!ok) return (false, null);
            return (true, rows is not null ? rows > 0 : null);
        }

        public Task<(bool success, bool? data)> DeleteAsync(dtoSqlRequest req, CancellationToken ct = default) => UpdateAsync(req, ct);

        public Task<(bool success, bool? data)> DeleteAsync(
            string query, string columnName, object columnValue,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
        {
            var p = new SqlParams().Add(columnName, columnValue);
            if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
            return DeleteAsync(new dtoSqlRequest(query, p, type), ct);
        }

        #endregion

        #region ------------------( الوجود )------------------

        public async Task<(bool success, bool? data)> IsExistAsync(dtoSqlRequest req, CancellationToken ct = default)
        {
            var (ok, value) = await __db.ExecuteScalarAsync<bool>(req, ct).ConfigureAwait(false);
            return ok ? (true, value) : (false, null);
        }

        public Task<(bool success, bool? data)> IsExistAsync(string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
            => IsExistAsync(new dtoSqlRequest(query, new SqlParams().Add(columnName, columnValue), type), ct);

        #endregion

        #region ------------------( المعاملة )------------------

        public Task<(bool success, bool? data)> ExecuteBatchOperationsAsync(IReadOnlyList<dtoSqlRequest> commands, CancellationToken ct = default)
            => __db.ExecuteTransactionAsync(commands, ct);

        #endregion

        #region ------------------( الإضافة الدفعية )------------------

        public async Task<(bool success, bool? data)> AddRecordsAsync(
            string query, string tableName, IReadOnlyList<Dictionary<string, object>> records,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(records);
            if (records.Count == 0) return (true, false);
            (bool success, int? rows) res;

            if (type == CommandType.StoredProcedure)
            {
                var p = new SqlParams();
                p.AddTable("@Records", clsDataTableConverter.Convert(records), $"{tableName}TableType");
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(query, p, type), ct).ConfigureAwait(false);
            }
            else
            {
                var cols = records[0].Keys.ToList();
                bool applyUserCol = userId.HasValue && !string.IsNullOrEmpty(userColumnName);
                if (applyUserCol && !cols.Contains(userColumnName!)) cols.Add(userColumnName!);

                var sqlText = __sql.BuildInsert(tableName, cols, records.Count);
                var p = new SqlParams((uint)(records.Count * cols.Count));
                for (int i = 0; i < records.Count; i++)
                {
                    foreach (var c in cols)
                    {
                        object v;
                        if (applyUserCol && c == userColumnName) v = userId!.Value;
                        else if (records[i].TryGetValue(c, out var rv)) v = rv ?? DBNull.Value;
                        else v = DBNull.Value;
                        p.Add($"{c}{i}", v);
                    }
                }
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(sqlText, p, type), ct).ConfigureAwait(false);
            }
            return res.success ? (true, res.rows > 0) : (false, null);
        }

        #endregion

        #region ------------------( التحديث الدفعي )------------------

        public async Task<(bool success, bool? data)> UpdateRecordsAsync(
            string query, string tableName, string columnName, IReadOnlyList<int> ids,
            Dictionary<string, object> updateValues,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            ArgumentNullException.ThrowIfNull(updateValues);
            if (ids.Count == 0) return (true, false);
            (bool success, int? rows) res;

            if (type == CommandType.StoredProcedure)
            {
                var p = new SqlParams();
                p.AddTable("@Ids", clsDataTableConverter.ConvertIds(columnName, ids), $"{columnName}TableType");
                p.AddTable("@Records", clsDataTableConverter.Convert([updateValues]), $"{tableName}TableType");
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(query, p, type), ct).ConfigureAwait(false);
            }
            else
            {
                var valuesCopy = new Dictionary<string, object>(updateValues);
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName))
                    valuesCopy[userColumnName] = userId.Value;

                var sqlText = __sql.BuildUpdate(tableName, valuesCopy.Keys.ToList(), columnName, ids.Count);
                var p = new SqlParams((uint)(valuesCopy.Count + ids.Count));
                foreach (var kv in valuesCopy) p.Add(kv.Key, kv.Value);
                for (int i = 0; i < ids.Count; i++) p.Add($"id{i}", ids[i]);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(sqlText, p, type), ct).ConfigureAwait(false);
            }
            return res.success ? (true, res.rows > 0) : (false, null);
        }

        #endregion

        #region ------------------( الحذف الدفعي )------------------

        public async Task<(bool success, bool? data)> DeleteRecordsByIdsAsync(
            string query, string tableName, string columnName, IReadOnlyList<int> ids,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.Text, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            if (ids.Count == 0) return (true, false);
            (bool success, int? rows) res;

            if (type == CommandType.StoredProcedure)
            {
                var p = new SqlParams();
                p.AddTable("@Ids", clsDataTableConverter.ConvertIds(columnName, ids), $"{columnName}TableType");
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(query, p, type), ct).ConfigureAwait(false);
            }
            else
            {
                var sqlText = __sql.BuildDeleteByIds(tableName, columnName, ids.Count);
                var p = new SqlParams((uint)(ids.Count + 1));
                for (int i = 0; i < ids.Count; i++) p.Add($"id{i}", ids[i]);
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName))
                {
                    sqlText += $" AND {__sql.Sanitize(userColumnName!)} = @userColumnValue";
                    p.Add("userColumnValue", userId.Value);
                }
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(sqlText, p, type), ct).ConfigureAwait(false);
            }
            return res.success ? (true, res.rows > 0) : (false, null);
        }

        #endregion

        #region ------------------( النتائج المتعددة )------------------

        public Task<(bool success, List<T1>? a, List<T2>? b)>
            GetListsAsync<T1, T2>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, CancellationToken ct = default)
                where T1 : class where T2 : class
            => __db.ExecuteResultsAsync(req, m1, m2, ct);

        public Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c)>
            GetListsAsync<T1, T2, T3>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, CancellationToken ct = default)
                where T1 : class where T2 : class where T3 : class
            => __db.ExecuteResultsAsync(req, m1, m2, m3, ct);

        public Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d)>
            GetListsAsync<T1, T2, T3, T4>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4, CancellationToken ct = default)
                where T1 : class where T2 : class where T3 : class where T4 : class
            => __db.ExecuteResultsAsync(req, m1, m2, m3, m4, ct);

        public Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d, List<T5>? e)>
            GetListsAsync<T1, T2, T3, T4, T5>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4,
                Func<SqlDataReader, T5> m5, CancellationToken ct = default)
                where T1 : class where T2 : class where T3 : class where T4 : class where T5 : class
            => __db.ExecuteResultsAsync(req, m1, m2, m3, m4, m5, ct);

        #endregion

        #region ------------------( شجرة الأب والأبناء )------------------

        /// <summary>مع مابرز</summary>
        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild> childMapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, childMapper,
                parentKeySelector, childForeignKeySelector, ct);

        /// <summary>بدون مابرز — يستخدم [GenerateMappersFor]</summary>
        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var cm = Runtime.__MapperRegistry.GetRequired<TChild>();
            return __db.ExecuteParentChildTreeAsync(req, pm, cm, parentKeySelector, childForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 2 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 3 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper, child3Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 4 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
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
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 5 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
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
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper, child5Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 2 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 3 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            var m3 = Runtime.__MapperRegistry.GetRequired<TChild3>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2, m3,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 4 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            var m3 = Runtime.__MapperRegistry.GetRequired<TChild3>();
            var m4 = Runtime.__MapperRegistry.GetRequired<TChild4>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2, m3, m4,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 5 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            Func<TChild5, object?> child5ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            var m3 = Runtime.__MapperRegistry.GetRequired<TChild3>();
            var m4 = Runtime.__MapperRegistry.GetRequired<TChild4>();
            var m5 = Runtime.__MapperRegistry.GetRequired<TChild5>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2, m3, m4, m5,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);
        }

        #endregion
    }

    #endregion
}
