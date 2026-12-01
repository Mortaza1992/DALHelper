using System.Data;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.SqlServer;

/// <summary>
/// Fluent, strongly-typed parameter builder for SQL Server. An explicit, more capable
/// alternative to passing an anonymous object as an executer's <c>parameters</c> argument -
/// gives full control over <see cref="SqlDbType"/>, precision/scale, and OUTPUT/RETURN
/// parameters, none of which an anonymous object can express. Passed directly as the
/// <c>parameters</c> argument (it implements <c>IReadOnlyList&lt;DbParameter&gt;</c> via
/// <see cref="absBaseParams{TParameter,TSelf}"/>), it is attached to the command as-is.
/// </summary>
public sealed class clsSqlParams : absOutputParamsBase<SqlParameter, clsSqlParams>
{
    public clsSqlParams() : base(8)
    {
    }

    public clsSqlParams(int capacity) : base(capacity)
    {
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string N(string name) => name.StartsWith("@") ? name : "@" + name;

    protected override string GetParameterName(SqlParameter p) => p.ParameterName;
    protected override string NormalizeName(string name) => N(name);
    protected override object? GetParameterValue(SqlParameter p) => p.Value;

    public clsSqlParams Add(string name, byte value) => AddCore(name, SqlDbType.TinyInt, value);
    public clsSqlParams Add(string name, byte? value) => AddCore(name, SqlDbType.TinyInt, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, short value) => AddCore(name, SqlDbType.SmallInt, value);
    public clsSqlParams Add(string name, short? value) => AddCore(name, SqlDbType.SmallInt, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, int value) => AddCore(name, SqlDbType.Int, value);
    public clsSqlParams Add(string name, int? value) => AddCore(name, SqlDbType.Int, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, long value) => AddCore(name, SqlDbType.BigInt, value);
    public clsSqlParams Add(string name, long? value) => AddCore(name, SqlDbType.BigInt, value ?? (object)DBNull.Value);

    public clsSqlParams Add(string name, float value) => AddCore(name, SqlDbType.Real, value);
    public clsSqlParams Add(string name, float? value) => AddCore(name, SqlDbType.Real, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, double value) => AddCore(name, SqlDbType.Float, value);
    public clsSqlParams Add(string name, double? value) => AddCore(name, SqlDbType.Float, value ?? (object)DBNull.Value);

    public clsSqlParams Add(string name, decimal value, byte precision = 18, byte scale = 2)
    {
        var p = new SqlParameter(N(name), SqlDbType.Decimal) { Value = value, Precision = precision, Scale = scale };
        AddInternal(p);
        return this;
    }

    public clsSqlParams Add(string name, decimal? value, byte precision = 18, byte scale = 2)
    {
        var p = new SqlParameter(N(name), SqlDbType.Decimal) { Value = value ?? (object)DBNull.Value, Precision = precision, Scale = scale };
        AddInternal(p);
        return this;
    }

    public clsSqlParams Add(string name, bool value) => AddCore(name, SqlDbType.Bit, value);
    public clsSqlParams Add(string name, bool? value) => AddCore(name, SqlDbType.Bit, value ?? (object)DBNull.Value);

    public clsSqlParams Add(string name, string? value) => AddCore(name, SqlDbType.NVarChar, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, char value) => AddCore(name, SqlDbType.NChar, value);
    public clsSqlParams Add(string name, char? value) => AddCore(name, SqlDbType.NChar, value ?? (object)DBNull.Value);

    public clsSqlParams Add(string name, DateTime value) => AddCore(name, SqlDbType.DateTime2, value);
    public clsSqlParams Add(string name, DateTime? value) => AddCore(name, SqlDbType.DateTime2, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, DateTimeOffset value) => AddCore(name, SqlDbType.DateTimeOffset, value);
    public clsSqlParams Add(string name, DateTimeOffset? value) => AddCore(name, SqlDbType.DateTimeOffset, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, TimeSpan value) => AddCore(name, SqlDbType.Time, value);
    public clsSqlParams Add(string name, TimeSpan? value) => AddCore(name, SqlDbType.Time, value ?? (object)DBNull.Value);
#if NET6_0_OR_GREATER
    public clsSqlParams Add(string name, DateOnly value) => AddCore(name, SqlDbType.Date, value);
    public clsSqlParams Add(string name, DateOnly? value) => AddCore(name, SqlDbType.Date, value ?? (object)DBNull.Value);
    public clsSqlParams Add(string name, TimeOnly value) => AddCore(name, SqlDbType.Time, value);
    public clsSqlParams Add(string name, TimeOnly? value) => AddCore(name, SqlDbType.Time, value ?? (object)DBNull.Value);
#endif

    public clsSqlParams Add(string name, Guid value) => AddCore(name, SqlDbType.UniqueIdentifier, value);
    public clsSqlParams Add(string name, Guid? value) => AddCore(name, SqlDbType.UniqueIdentifier, value ?? (object)DBNull.Value);

    public clsSqlParams Add(string name, byte[]? value) => AddCore(name, SqlDbType.VarBinary, value ?? (object)DBNull.Value);

    #region Output Parameters

    /// <summary>Use size = <see cref="MAX"/> for MAX types (NVARCHAR(MAX), VARBINARY(MAX), ...).</summary>
    public const int MAX = -1;

    public clsSqlParams AddOutput(string name, SqlDbType type)
    {
        var p = new SqlParameter(N(name), type) { Direction = ParameterDirection.Output };
        AddInternal(p);
        return this;
    }

    public clsSqlParams AddOutput(string name, SqlDbType type, int size)
    {
        var p = new SqlParameter(N(name), type) { Direction = ParameterDirection.Output, Size = size };
        AddInternal(p);
        return this;
    }

    /// <summary>Decimal/Numeric output parameter.</summary>
    public clsSqlParams AddOutput(string name, byte precision, byte scale)
    {
        var p = new SqlParameter(N(name), SqlDbType.Decimal)
        {
            Direction = ParameterDirection.Output,
            Precision = precision,
            Scale = scale
        };
        AddInternal(p);
        return this;
    }

    public clsSqlParams AddOutput(string name, SqlDbType type, byte precision, byte scale)
    {
        var p = new SqlParameter(N(name), type)
        {
            Direction = ParameterDirection.Output,
            Precision = precision,
            Scale = scale
        };
        AddInternal(p);
        return this;
    }

    public clsSqlParams AddOutput(string name, SqlDbType type, int size, byte precision, byte scale)
    {
        var p = new SqlParameter(N(name), type)
        {
            Direction = ParameterDirection.Output,
            Size = size,
            Precision = precision,
            Scale = scale
        };
        AddInternal(p);
        return this;
    }

    #endregion

    public clsSqlParams AddReturn()
    {
        var p = new SqlParameter("@ReturnValue", SqlDbType.Int) { Direction = ParameterDirection.ReturnValue };
        AddInternal(p);
        return this;
    }

    /// <summary>Reflection-based convenience for building parameters from an existing object's public properties. Opt-in only - every other Add overload is reflection-free.</summary>
    public clsSqlParams AddObject(object obj, bool ignoreNull = false)
    {
        foreach (var prop in obj.GetType().GetProperties())
        {
            var val = prop.GetValue(obj);
            if (ignoreNull && val is null) continue;
            Add(prop.Name, val);
        }
        return this;
    }

    public clsSqlParams AddDictionary(IDictionary<string, object?> dict)
    {
        foreach (var kv in dict) Add(kv.Key, kv.Value);
        return this;
    }

    /// <summary>Table-Valued Parameter (TVP) - a capability specific to SQL Server, with no equivalent on the other providers.</summary>
    public clsSqlParams AddTable(string name, DataTable table, string typeName)
    {
        AddCore(name, SqlDbType.Structured, table, typeName);
        return this;
    }

    public clsSqlParams Add<T>(string name, T value) => AddCore(name, SqlDbType.Variant, value ?? (object)DBNull.Value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private clsSqlParams AddCore(string name, SqlDbType type, object value, string? typeName = null)
    {
        var p = new SqlParameter(N(name), type) { Value = value };
        if (!string.IsNullOrEmpty(typeName)) p.TypeName = typeName;
        AddInternal(p);
        return this;
    }
}
