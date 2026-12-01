using System.Runtime.CompilerServices;
using MySqlConnector;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.MySql;

/// <summary>
/// Fluent, strongly-typed parameter builder for MySQL. Deliberately narrower than
/// <c>clsSqlParams</c> in two specific ways that reflect real MySQL capability, not
/// laziness: there is no <c>AddReturn()</c> (MySQL stored *procedures* have IN/OUT/INOUT
/// parameters but, unlike SQL Server, no scalar RETURN value - only stored *functions* do,
/// and this library targets <c>CommandType.StoredProcedure</c>), and no
/// <c>AddTable()</c>/table-valued-parameter equivalent (MySQL has no TVP concept at all).
/// </summary>
public sealed class clsMySqlParams : absOutputParamsBase<MySqlParameter, clsMySqlParams>
{
    public clsMySqlParams() : base(8)
    {
    }

    public clsMySqlParams(int capacity) : base(capacity)
    {
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string N(string name) => name.StartsWith("@") ? name : "@" + name;

    protected override string GetParameterName(MySqlParameter p) => p.ParameterName;
    protected override string NormalizeName(string name) => N(name);
    protected override object? GetParameterValue(MySqlParameter p) => p.Value;

    public clsMySqlParams Add(string name, byte value) => AddCore(name, MySqlDbType.UByte, value);
    public clsMySqlParams Add(string name, byte? value) => AddCore(name, MySqlDbType.UByte, value ?? (object)DBNull.Value);
    public clsMySqlParams Add(string name, short value) => AddCore(name, MySqlDbType.Int16, value);
    public clsMySqlParams Add(string name, short? value) => AddCore(name, MySqlDbType.Int16, value ?? (object)DBNull.Value);
    public clsMySqlParams Add(string name, int value) => AddCore(name, MySqlDbType.Int32, value);
    public clsMySqlParams Add(string name, int? value) => AddCore(name, MySqlDbType.Int32, value ?? (object)DBNull.Value);
    public clsMySqlParams Add(string name, long value) => AddCore(name, MySqlDbType.Int64, value);
    public clsMySqlParams Add(string name, long? value) => AddCore(name, MySqlDbType.Int64, value ?? (object)DBNull.Value);

    public clsMySqlParams Add(string name, float value) => AddCore(name, MySqlDbType.Float, value);
    public clsMySqlParams Add(string name, float? value) => AddCore(name, MySqlDbType.Float, value ?? (object)DBNull.Value);
    public clsMySqlParams Add(string name, double value) => AddCore(name, MySqlDbType.Double, value);
    public clsMySqlParams Add(string name, double? value) => AddCore(name, MySqlDbType.Double, value ?? (object)DBNull.Value);

    public clsMySqlParams Add(string name, decimal value, byte precision = 18, byte scale = 2)
    {
        var p = new MySqlParameter(N(name), MySqlDbType.NewDecimal) { Value = value, Precision = precision, Scale = scale };
        AddInternal(p);
        return this;
    }

    public clsMySqlParams Add(string name, decimal? value, byte precision = 18, byte scale = 2)
    {
        var p = new MySqlParameter(N(name), MySqlDbType.NewDecimal) { Value = value ?? (object)DBNull.Value, Precision = precision, Scale = scale };
        AddInternal(p);
        return this;
    }

    public clsMySqlParams Add(string name, bool value) => AddCore(name, MySqlDbType.Bool, value);
    public clsMySqlParams Add(string name, bool? value) => AddCore(name, MySqlDbType.Bool, value ?? (object)DBNull.Value);

    public clsMySqlParams Add(string name, string? value) => AddCore(name, MySqlDbType.VarChar, value ?? (object)DBNull.Value);

    // MySQL has no dedicated single-character type at the wire-protocol level - a char is
    // just a one-character VarChar.
    public clsMySqlParams Add(string name, char value) => AddCore(name, MySqlDbType.VarChar, value.ToString());
    public clsMySqlParams Add(string name, char? value) => AddCore(name, MySqlDbType.VarChar, value?.ToString() ?? (object)DBNull.Value);

    public clsMySqlParams Add(string name, DateTime value) => AddCore(name, MySqlDbType.DateTime, value);
    public clsMySqlParams Add(string name, DateTime? value) => AddCore(name, MySqlDbType.DateTime, value ?? (object)DBNull.Value);
    public clsMySqlParams Add(string name, TimeSpan value) => AddCore(name, MySqlDbType.Time, value);
    public clsMySqlParams Add(string name, TimeSpan? value) => AddCore(name, MySqlDbType.Time, value ?? (object)DBNull.Value);
#if NET6_0_OR_GREATER
    public clsMySqlParams Add(string name, DateOnly value) => AddCore(name, MySqlDbType.Date, value);
    public clsMySqlParams Add(string name, DateOnly? value) => AddCore(name, MySqlDbType.Date, value ?? (object)DBNull.Value);
    public clsMySqlParams Add(string name, TimeOnly value) => AddCore(name, MySqlDbType.Time, value);
    public clsMySqlParams Add(string name, TimeOnly? value) => AddCore(name, MySqlDbType.Time, value ?? (object)DBNull.Value);
#endif

    public clsMySqlParams Add(string name, Guid value) => AddCore(name, MySqlDbType.Guid, value);
    public clsMySqlParams Add(string name, Guid? value) => AddCore(name, MySqlDbType.Guid, value ?? (object)DBNull.Value);

    public clsMySqlParams Add(string name, byte[]? value) => AddCore(name, MySqlDbType.Blob, value ?? (object)DBNull.Value);

    #region Output / InOut Parameters

    public clsMySqlParams AddOutput(string name, MySqlDbType type)
    {
        var p = new MySqlParameter(N(name), type) { Direction = System.Data.ParameterDirection.Output };
        AddInternal(p);
        return this;
    }

    public clsMySqlParams AddOutput(string name, MySqlDbType type, int size)
    {
        var p = new MySqlParameter(N(name), type) { Direction = System.Data.ParameterDirection.Output, Size = size };
        AddInternal(p);
        return this;
    }

    /// <summary>Decimal/Numeric output parameter.</summary>
    public clsMySqlParams AddOutput(string name, byte precision, byte scale)
    {
        var p = new MySqlParameter(N(name), MySqlDbType.NewDecimal)
        {
            Direction = System.Data.ParameterDirection.Output,
            Precision = precision,
            Scale = scale
        };
        AddInternal(p);
        return this;
    }

    public clsMySqlParams AddInOut(string name, MySqlDbType type, object value)
    {
        var p = new MySqlParameter(N(name), type) { Direction = System.Data.ParameterDirection.InputOutput, Value = value };
        AddInternal(p);
        return this;
    }

    #endregion

    /// <summary>Reflection-based convenience for building parameters from an existing object's public properties. Opt-in only - every other Add overload is reflection-free.</summary>
    public clsMySqlParams AddObject(object obj, bool ignoreNull = false)
    {
        foreach (var prop in obj.GetType().GetProperties())
        {
            var val = prop.GetValue(obj);
            if (ignoreNull && val is null) continue;
            Add(prop.Name, val);
        }
        return this;
    }

    public clsMySqlParams AddDictionary(IDictionary<string, object?> dict)
    {
        foreach (var kv in dict) Add(kv.Key, kv.Value);
        return this;
    }

    public clsMySqlParams Add<T>(string name, T value) => AddCore(name, MySqlDbType.VarChar, value ?? (object)DBNull.Value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private clsMySqlParams AddCore(string name, MySqlDbType type, object value)
    {
        AddInternal(new MySqlParameter(N(name), type) { Value = value });
        return this;
    }
}
