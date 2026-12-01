using System.Runtime.CompilerServices;
using Npgsql;
using NpgsqlTypes;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.PostgreSQL;

/// <summary>
/// Fluent, strongly-typed parameter builder for PostgreSQL. Like <c>clsMySqlParams</c>, has
/// no <c>AddReturn()</c> (a PostgreSQL function's return value comes back as a normal
/// result set, not an ADO.NET output/return parameter) and no table-valued-parameter
/// equivalent. Unlike the others, it *adds* one PostgreSQL-specific capability -
/// <see cref="AddArray{T}"/> - since native array columns are a genuine PostgreSQL
/// strength with no equivalent on SQL Server or MySQL.
/// </summary>
public sealed class clsNpgsqlParams : absOutputParamsBase<NpgsqlParameter, clsNpgsqlParams>
{
    public clsNpgsqlParams() : base(8)
    {
    }

    public clsNpgsqlParams(int capacity) : base(capacity)
    {
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string N(string name) => name.StartsWith("@") ? name : "@" + name;

    protected override string GetParameterName(NpgsqlParameter p) => p.ParameterName;
    protected override string NormalizeName(string name) => N(name);
    protected override object? GetParameterValue(NpgsqlParameter p) => p.Value;

    // PostgreSQL has no native 1-byte integer type; Smallint is the narrowest fit for a C# byte.
    public clsNpgsqlParams Add(string name, byte value) => AddCore(name, NpgsqlDbType.Smallint, value);
    public clsNpgsqlParams Add(string name, byte? value) => AddCore(name, NpgsqlDbType.Smallint, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, short value) => AddCore(name, NpgsqlDbType.Smallint, value);
    public clsNpgsqlParams Add(string name, short? value) => AddCore(name, NpgsqlDbType.Smallint, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, int value) => AddCore(name, NpgsqlDbType.Integer, value);
    public clsNpgsqlParams Add(string name, int? value) => AddCore(name, NpgsqlDbType.Integer, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, long value) => AddCore(name, NpgsqlDbType.Bigint, value);
    public clsNpgsqlParams Add(string name, long? value) => AddCore(name, NpgsqlDbType.Bigint, value ?? (object)DBNull.Value);

    public clsNpgsqlParams Add(string name, float value) => AddCore(name, NpgsqlDbType.Real, value);
    public clsNpgsqlParams Add(string name, float? value) => AddCore(name, NpgsqlDbType.Real, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, double value) => AddCore(name, NpgsqlDbType.Double, value);
    public clsNpgsqlParams Add(string name, double? value) => AddCore(name, NpgsqlDbType.Double, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, decimal value) => AddCore(name, NpgsqlDbType.Numeric, value);
    public clsNpgsqlParams Add(string name, decimal? value) => AddCore(name, NpgsqlDbType.Numeric, value ?? (object)DBNull.Value);

    public clsNpgsqlParams Add(string name, bool value) => AddCore(name, NpgsqlDbType.Boolean, value);
    public clsNpgsqlParams Add(string name, bool? value) => AddCore(name, NpgsqlDbType.Boolean, value ?? (object)DBNull.Value);

    // Postgres docs explicitly recommend `text` over `varchar(n)` - there is no performance
    // difference, and text has no arbitrary length cap to run into later.
    public clsNpgsqlParams Add(string name, string? value) => AddCore(name, NpgsqlDbType.Text, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, char value) => AddCore(name, NpgsqlDbType.Char, value.ToString());
    public clsNpgsqlParams Add(string name, char? value) => AddCore(name, NpgsqlDbType.Char, value?.ToString() ?? (object)DBNull.Value);

    public clsNpgsqlParams Add(string name, DateTime value) => AddCore(name, NpgsqlDbType.Timestamp, value);
    public clsNpgsqlParams Add(string name, DateTime? value) => AddCore(name, NpgsqlDbType.Timestamp, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, DateTimeOffset value) => AddCore(name, NpgsqlDbType.TimestampTz, value);
    public clsNpgsqlParams Add(string name, DateTimeOffset? value) => AddCore(name, NpgsqlDbType.TimestampTz, value ?? (object)DBNull.Value);

    // TimeSpan represents a duration in .NET, which maps onto PostgreSQL's INTERVAL type -
    // not TIME (a time-of-day), which TimeOnly (below) covers instead.
    public clsNpgsqlParams Add(string name, TimeSpan value) => AddCore(name, NpgsqlDbType.Interval, value);
    public clsNpgsqlParams Add(string name, TimeSpan? value) => AddCore(name, NpgsqlDbType.Interval, value ?? (object)DBNull.Value);
#if NET6_0_OR_GREATER
    public clsNpgsqlParams Add(string name, DateOnly value) => AddCore(name, NpgsqlDbType.Date, value);
    public clsNpgsqlParams Add(string name, DateOnly? value) => AddCore(name, NpgsqlDbType.Date, value ?? (object)DBNull.Value);
    public clsNpgsqlParams Add(string name, TimeOnly value) => AddCore(name, NpgsqlDbType.Time, value);
    public clsNpgsqlParams Add(string name, TimeOnly? value) => AddCore(name, NpgsqlDbType.Time, value ?? (object)DBNull.Value);
#endif

    public clsNpgsqlParams Add(string name, Guid value) => AddCore(name, NpgsqlDbType.Uuid, value);
    public clsNpgsqlParams Add(string name, Guid? value) => AddCore(name, NpgsqlDbType.Uuid, value ?? (object)DBNull.Value);

    public clsNpgsqlParams Add(string name, byte[]? value) => AddCore(name, NpgsqlDbType.Bytea, value ?? (object)DBNull.Value);

    /// <summary>
    /// PostgreSQL-specific: binds a native array column/parameter (e.g. <c>integer[]</c>,
    /// <c>text[]</c>) directly, with no row-per-element workaround needed the way SQL
    /// Server (via a TVP) or MySQL (not supported at all) would require.
    /// </summary>
    public clsNpgsqlParams AddArray<T>(string name, T[]? values, NpgsqlDbType elementType)
    {
        var p = new NpgsqlParameter(N(name), NpgsqlDbType.Array | elementType) { Value = values ?? (object)DBNull.Value };
        AddInternal(p);
        return this;
    }

    #region Output / InOut Parameters

    public clsNpgsqlParams AddOutput(string name, NpgsqlDbType type)
    {
        var p = new NpgsqlParameter(N(name), type) { Direction = System.Data.ParameterDirection.Output };
        AddInternal(p);
        return this;
    }

    public clsNpgsqlParams AddInOut(string name, NpgsqlDbType type, object value)
    {
        var p = new NpgsqlParameter(N(name), type) { Direction = System.Data.ParameterDirection.InputOutput, Value = value };
        AddInternal(p);
        return this;
    }

    #endregion

    /// <summary>Reflection-based convenience for building parameters from an existing object's public properties. Opt-in only - every other Add overload is reflection-free.</summary>
    public clsNpgsqlParams AddObject(object obj, bool ignoreNull = false)
    {
        foreach (var prop in obj.GetType().GetProperties())
        {
            var val = prop.GetValue(obj);
            if (ignoreNull && val is null) continue;
            Add(prop.Name, val);
        }
        return this;
    }

    public clsNpgsqlParams AddDictionary(IDictionary<string, object?> dict)
    {
        foreach (var kv in dict) Add(kv.Key, kv.Value);
        return this;
    }

    public clsNpgsqlParams Add<T>(string name, T value) => AddCore(name, NpgsqlDbType.Text, value?.ToString() ?? (object)DBNull.Value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private clsNpgsqlParams AddCore(string name, NpgsqlDbType type, object value)
    {
        AddInternal(new NpgsqlParameter(N(name), type) { Value = value });
        return this;
    }
}
