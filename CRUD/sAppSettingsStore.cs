using Microsoft.Data.SqlClient;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace DBHelper
{
    #region =============================( فئات التهيئة والتسجيل )=============================

    public sealed class sAppSettingsStore : IAppSettingsStore
    {
        private readonly string __path;
        private readonly object __lock = new();
        private static readonly JsonSerializerOptions __writeOpts = new() { WriteIndented = true };

        public sAppSettingsStore(string? path = null) => __path = path ?? Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");

        public string? GetConnectionString(string name)
        {
            lock (__lock)
            {
                if (!File.Exists(__path)) return null;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(__path));
                    return doc.RootElement.TryGetProperty("ConnectionStrings", out var conns) && conns.TryGetProperty(name, out var v) ? v.GetString() : null;
                }
                catch { return null; }
            }
        }

        public void EnsureDefault(string name, string defaultValue)
        {
            lock (__lock)
            {
                JsonObject root;
                if (File.Exists(__path)) { try { root = JsonNode.Parse(File.ReadAllText(__path)) as JsonObject ?? new JsonObject(); } catch { root = new JsonObject(); } }
                else root = new JsonObject();
                if (root["ConnectionStrings"] is not JsonObject conns) { conns = new JsonObject(); root["ConnectionStrings"] = conns; }
                if (!conns.ContainsKey(name))
                {
                    conns[name] = JsonValue.Create(defaultValue);
                    var dir = Path.GetDirectoryName(__path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(__path, root.ToJsonString(__writeOpts));
                }
            }
        }
    }

    public sealed class sStaticConnectionStringProvider : IConnectionStringProvider
    {
        private readonly string __cs;
        public sStaticConnectionStringProvider(string connectionString)
            => __cs = string.IsNullOrWhiteSpace(connectionString) ? throw new ArgumentException("Connection string فارغة.", nameof(connectionString)) : connectionString;
        public string GetConnectionString() => __cs;
    }

    public sealed class sAppSettingsConnectionStringProvider : IConnectionStringProvider
    {
        private readonly IAppSettingsStore __store;
        private readonly string __name;
        private readonly string __default;
        public sAppSettingsConnectionStringProvider(IAppSettingsStore store, string name = "SqlServer", string? defaultValue = null)
        { __store = store; __name = name; __default = defaultValue ?? string.Empty; }
        public string GetConnectionString()
        {
            var cs = __store.GetConnectionString(__name);
            if (string.IsNullOrWhiteSpace(cs)) { __store.EnsureDefault(__name, __default); cs = __store.GetConnectionString(__name); }
            return string.IsNullOrWhiteSpace(cs) ? throw new InvalidOperationException($"Connection string '{__name}' غير مهيأة.") : cs;
        }
    }

    public sealed class sConsoleLogSink : ILogSink
    {
        private readonly enLogLevel __min;
        public sConsoleLogSink(enLogLevel minLevel = enLogLevel.Warning) => __min = minLevel;
        public ValueTask WriteAsync(recLogEntry entry, CancellationToken ct = default)
        {
            if (entry.Level < __min) return default;
            Console.WriteLine($"[{entry.Timestamp:HH:mm:ss}] [{entry.Level}] {entry.Title}: {entry.Message}");
            return default;
        }
    }

    public sealed class sFileLogSink : ILogSink, IAsyncDisposable
    {
        private readonly Channel<recLogEntry> __channel;
        private readonly Task __worker;
        private readonly string __dir;
        private readonly enLogLevel __min;
        private readonly CancellationTokenSource __cts;

        public sFileLogSink(string dir, enLogLevel minLevel = enLogLevel.Warning, int capacity = 10_000)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be at least 1.");
            __dir = dir; __min = minLevel;
            Directory.CreateDirectory(dir);
            __channel = Channel.CreateBounded<recLogEntry>(new BoundedChannelOptions(capacity)
            { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true, SingleWriter = false });
            __cts = new CancellationTokenSource();
            __worker = Task.Run(__ProcessLoopAsync);
        }

        public ValueTask WriteAsync(recLogEntry entry, CancellationToken ct = default)
        {
            if (entry.Level < __min) return default;
            __channel.Writer.TryWrite(entry);
            return default;
        }

        private async Task __ProcessLoopAsync()
        {
            var buffer = new List<recLogEntry>(128);
            var reader = __channel.Reader;
            try
            {
                while (await reader.WaitToReadAsync(__cts.Token).ConfigureAwait(false))
                {
                    buffer.Clear();
                    while (buffer.Count < 128 && reader.TryRead(out var e)) buffer.Add(e);
                    if (buffer.Count > 0) await __FlushAsync(buffer).ConfigureAwait(false);
                    if (buffer.Count == 128) await Task.Delay(150, __cts.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
        }

        private async Task __FlushAsync(List<recLogEntry> entries)
        {
            try
            {
                foreach (var g in entries.GroupBy(e => e.Timestamp.ToString("yyyy-MM-dd")))
                {
                    var path = Path.Combine(__dir, $"log_{g.Key}.log");
                    var sb = new StringBuilder(g.Count() * 128);
                    foreach (var e in g)
                    {
                        sb.Append(e.Timestamp.ToString("HH:mm:ss.fff"))
                          .Append(" | ").Append(e.Level)
                          .Append(" | ").Append(e.Category)
                          .Append(" | ").Append(e.Title)
                          .Append(" | ").Append(e.Message);
                        if (e.Exception != null)
                            sb.Append(" | EX: ").Append(e.Exception.GetType().Name).Append(": ").Append(e.Exception.Message);
                        sb.AppendLine();
                    }
                    await File.AppendAllTextAsync(path, sb.ToString(), __cts.Token).ConfigureAwait(false);
                }
            }
            catch { }
        }

        public async ValueTask DisposeAsync()
        {
            __channel.Writer.TryComplete();
            __cts.Cancel();
            try { await __worker.ConfigureAwait(false); } catch { }
            __cts.Dispose();
        }
    }

    public sealed class sCompositeLogger : IErrorLogger
    {
        private readonly ILogSink[] __sinks;
        public sCompositeLogger(IEnumerable<ILogSink> sinks) => __sinks = sinks.ToArray();
        public sCompositeLogger(params ILogSink[] sinks) => __sinks = (ILogSink[])sinks.Clone();

        public void Log(string category, string title, string message, Exception? ex = null, enLogLevel level = enLogLevel.Error)
        {
            var entry = new recLogEntry(DateTimeOffset.UtcNow, level, category, title, message, ex);
            foreach (var s in __sinks) { try { _ = s.WriteAsync(entry); } catch { } }
        }

        public void LogTransient(string operation, int attempt, int delayMs, Exception ex)
            => Log("Transient", operation, $"attempt {attempt}, retry in {delayMs}ms: {ex.Message}", ex, enLogLevel.Warning);
    }

    public sealed class clsSqlExecutorOptions
    {
        public int CommandTimeoutSeconds { get; set; } = 30;
        public bool RethrowInDebug { get; set; } = true;
    }

    public sealed class sDefaultRetryPolicy : IRetryPolicy
    {
        private static readonly HashSet<int> __transient =
        [-2, 1205, 4060, 10928, 10929, 40197, 40501, 40613, 233, 64, 18401, 18456, 20, 17197, 11001, 10053, 10054, 10060];
        private readonly IErrorLogger __logger;
        public sDefaultRetryPolicy(IErrorLogger logger) => __logger = logger;

        public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, string operationName,
            byte maxAttempts = 5, ushort baseDelayMs = 500, CancellationToken ct = default)
        {
            Exception? last = null;
            for (byte attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try { return await operation(ct).ConfigureAwait(false); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (SqlException ex) when (IsTransient(ex))
                {
                    last = ex;
                    int delay = __BackoffWithJitter(baseDelayMs, attempt);
                    __logger.LogTransient(operationName, attempt, delay, ex);
                    if (attempt < maxAttempts) await Task.Delay(delay, ct).ConfigureAwait(false);
                }
            }
            throw new InvalidOperationException($"Operation '{operationName}' failed after {maxAttempts} attempts.", last);
        }

        public static bool IsTransient(SqlException ex)
        {
            if (ex.Errors is null || ex.Errors.Count == 0) return false;
            foreach (SqlError err in ex.Errors) if (__transient.Contains(err.Number)) return true;
            return false;
        }

        private static int __BackoffWithJitter(int baseMs, int attempt)
        {
            double capped = Math.Min(baseMs * Math.Pow(2, attempt - 1), 10_000);
            double jitter = capped * (Random.Shared.NextDouble() * 0.6 - 0.3);
            return (int)Math.Max(50, capped + jitter);
        }
    }

    public sealed class sNoRetryPolicy : IRetryPolicy
    {
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> op, string name,
            byte maxAttempts = 5, ushort baseDelayMs = 500, CancellationToken ct = default) => op(ct);
    }

    internal sealed class sSqlQueryBuilder : ISqlQueryBuilder
    {
        private readonly ConcurrentDictionary<string, string> __cache = new(StringComparer.Ordinal);
        public string Sanitize(string name) => __cache.GetOrAdd(name, static n => $"[{n.Replace("]", "]]")}]");

        public string BuildInsert(string tableName, IReadOnlyList<string> columns, int rowCount)
        {
            if (rowCount == 0 || columns.Count == 0) return string.Empty;
            var sb = new StringBuilder(64 + rowCount * columns.Count * 8);
            sb.Append("INSERT INTO ").Append(Sanitize(tableName)).Append(" (");
            for (int i = 0; i < columns.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(Sanitize(columns[i])); }
            sb.Append(") VALUES ");
            for (int r = 0; r < rowCount; r++)
            {
                if (r > 0) sb.Append(", ");
                sb.Append('(');
                for (int c = 0; c < columns.Count; c++) { if (c > 0) sb.Append(", "); sb.Append('@').Append(columns[c]).Append(r); }
                sb.Append(')');
            }
            return sb.ToString();
        }

        public string BuildUpdate(string tableName, IReadOnlyList<string> setColumns, string whereColumn, int idCount)
        {
            var sb = new StringBuilder(64 + setColumns.Count * 16 + idCount * 8);
            sb.Append("UPDATE ").Append(Sanitize(tableName)).Append(" SET ");
            for (int i = 0; i < setColumns.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(Sanitize(setColumns[i])).Append(" = @").Append(setColumns[i]); }
            sb.Append(" WHERE ").Append(Sanitize(whereColumn)).Append(" IN (");
            for (int i = 0; i < idCount; i++) { if (i > 0) sb.Append(','); sb.Append("@id").Append(i); }
            sb.Append(')');
            return sb.ToString();
        }

        public string BuildDeleteByIds(string tableName, string columnName, int idCount)
        {
            var sb = new StringBuilder(64 + idCount * 8);
            sb.Append("DELETE FROM ").Append(Sanitize(tableName)).Append(" WHERE ").Append(Sanitize(columnName)).Append(" IN (");
            for (int i = 0; i < idCount; i++) { if (i > 0) sb.Append(','); sb.Append("@id").Append(i); }
            sb.Append(')');
            return sb.ToString();
        }
    }

    public static class clsDataTableConverter
    {
        public static DataTable Convert(IReadOnlyList<Dictionary<string, object>> records)
        {
            ArgumentNullException.ThrowIfNull(records);
            var dt = new DataTable();
            if (records.Count == 0) return dt;
            var first = records[0];
            foreach (var kv in first) dt.Columns.Add(kv.Key, kv.Value?.GetType() ?? typeof(object));
            var cols = dt.Columns.Cast<DataColumn>().ToArray();
            foreach (var rec in records)
            {
                var row = dt.NewRow();
                for (int i = 0; i < cols.Length; i++)
                {
                    var col = cols[i];
                    row[col] = rec.TryGetValue(col.ColumnName, out var v) && v is not null ? v : DBNull.Value;
                }
                dt.Rows.Add(row);
            }
            return dt;
        }

        public static DataTable ConvertIds(string columnName, IEnumerable<int> ids)
        {
            ArgumentNullException.ThrowIfNull(columnName);
            ArgumentNullException.ThrowIfNull(ids);
            var dt = new DataTable();
            dt.Columns.Add(columnName, typeof(int));
            foreach (var id in ids) dt.Rows.Add(id);
            return dt;
        }
    }

    public static class clsDataReaderExtensions
    {
        public static byte GetByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<byte>(i); }
        public static byte? GetNullableByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<byte>(i); }
        public static sbyte GetSByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<sbyte>(i); }
        public static sbyte? GetNullableSByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<sbyte>(i); }
        public static short GetShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<short>(i); }
        public static short? GetNullableShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<short>(i); }
        public static ushort GetUShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<ushort>(i); }
        public static ushort? GetNullableUShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<ushort>(i); }
        public static int GetInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<int>(i); }
        public static int? GetNullableInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<int>(i); }
        public static uint GetUInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<uint>(i); }
        public static uint? GetNullableUInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<uint>(i); }
        public static long GetLong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<long>(i); }
        public static long? GetNullableLong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<long>(i); }
        public static ulong GetULong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<ulong>(i); }
        public static ulong? GetNullableULong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<ulong>(i); }
        public static float GetFloat(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<float>(i); }
        public static float? GetNullableFloat(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<float>(i); }
        public static double GetDouble(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<double>(i); }
        public static double? GetNullableDouble(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<double>(i); }
        public static decimal GetDecimal(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<decimal>(i); }
        public static decimal? GetNullableDecimal(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<decimal>(i); }
        public static bool GetBoolean(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<bool>(i); }
        public static bool? GetNullableBoolean(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<bool>(i); }
        public static char GetChar(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<char>(i); }
        public static char? GetNullableChar(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<char>(i); }
        public static string? GetString(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<string>(i); }
        public static string GetNotNullString(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? string.Empty : r.GetFieldValue<string>(i); }
        public static DateTime GetDateTime(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<DateTime>(i); }
        public static DateTime? GetNullableDateTime(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<DateTime>(i); }
        public static DateTimeOffset GetDateTimeOffset(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<DateTimeOffset>(i); }
        public static DateTimeOffset? GetNullableDateTimeOffset(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<DateTimeOffset>(i); }
        public static TimeSpan GetTimeSpan(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<TimeSpan>(i); }
        public static TimeSpan? GetNullableTimeSpan(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<TimeSpan>(i); }
        public static Guid GetGuid(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<Guid>(i); }
        public static Guid? GetNullableGuid(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<Guid>(i); }
        public static byte[]? GetBinary(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<byte[]>(i); }
        public static byte[] GetNotNullBinary(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? Array.Empty<byte>() : r.GetFieldValue<byte[]>(i); }

        public static TEnum GetEnum<TEnum>(this SqlDataReader r, string name) where TEnum : struct, Enum
        { var i = r.GetOrdinal(name); if (r.IsDBNull(i)) return default; return __ConvertEnum<TEnum>(r.GetValue(i)); }

        public static TEnum? GetNullableEnum<TEnum>(this SqlDataReader r, string name) where TEnum : struct, Enum
        { var i = r.GetOrdinal(name); if (r.IsDBNull(i)) return null; return __ConvertEnum<TEnum>(r.GetValue(i)); }

        private static TEnum __ConvertEnum<TEnum>(object value) where TEnum : struct, Enum
        {
            if (value is TEnum enumValue) return enumValue;
            if (value is string text)
            {
                if (Enum.TryParse(text, true, out TEnum parsed)) return parsed;
                if (long.TryParse(text, out var number)) return (TEnum)Enum.ToObject(typeof(TEnum), number);
                throw new FormatException($"Cannot convert value '{text}' to enum {typeof(TEnum).Name}.");
            }
            return (TEnum)Enum.ToObject(typeof(TEnum), value);
        }

#if NET6_0_OR_GREATER
        public static DateOnly GetDateOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<DateOnly>(i); }
        public static DateOnly? GetNullableDateOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<DateOnly>(i); }
        public static TimeOnly GetTimeOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<TimeOnly>(i); }
        public static TimeOnly? GetNullableTimeOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<TimeOnly>(i); }
#endif

        public static T? Get<T>(this SqlDataReader r, string name)
        {
            var i = r.GetOrdinal(name);
            return r.IsDBNull(i) ? default : r.GetFieldValue<T>(i);
        }
    }

    #endregion
}
