using System.Runtime.CompilerServices;
using Oracle.ManagedDataAccess.Client;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.Oracle;

/// <summary>
/// Fluent, strongly-typed parameter builder for Oracle. Several choices here reflect real
/// constraints of the ODP.NET *managed* driver (<c>Oracle.ManagedDataAccess.Core</c>), not
/// arbitrary omissions:
/// <list type="bullet">
/// <item><c>OracleDbType.Boolean</c> is documented as "Not Available in ODP.NET, Managed
/// Driver" - <see cref="Add(string,bool)"/> uses <c>Decimal</c> (NUMBER(1), 0/1) instead,
/// the conventional Oracle boolean-column emulation.</item>
/// <item>Oracle has no native GUID/UUID type - <see cref="Add(string,Guid)"/> stores the
/// 16-byte binary form as <c>Raw</c>.</item>
/// <item>Oracle has no native time-of-day type (only DATE and TIMESTAMP, both full
/// datetimes) - there is deliberately no <c>TimeOnly</c> overload here, unlike the other
/// four providers.</item>
/// <item>Unlike SQL Server/MySQL/PostgreSQL (whose parameter names conventionally include
/// their "@" prefix), ODP.NET expects <c>OracleParameter.ParameterName</c> to be the
/// *bare* name with no leading colon - the colon is only used in the SQL/PL-SQL text
/// itself (<c>:Name</c>); every <c>Add</c> overload below strips one if you pass it by
/// habit.</item>
/// </list>
/// It also *adds* one Oracle-specific capability, <see cref="AddRefCursorOutput"/>: unlike
/// the other four providers, an Oracle stored procedure does not implicitly return a
/// result set - the procedure must OUT an explicit <c>SYS_REFCURSOR</c> parameter, which
/// this binds correctly (<c>OracleCommand.BindByName</c> is already forced on by
/// <c>clsOracleConnectionFactory</c>, so the cursor comes back mapped to the right name).
/// </summary>
public sealed class clsOracleParams : absOutputParamsBase<OracleParameter, clsOracleParams>
{
    public clsOracleParams() : base(8)
    {
    }

    public clsOracleParams(int capacity) : base(capacity)
    {
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string N(string name) => name.TrimStart(':');

    protected override string GetParameterName(OracleParameter p) => p.ParameterName;
    protected override string NormalizeName(string name) => N(name);
    protected override object? GetParameterValue(OracleParameter p) => p.Value;

    public clsOracleParams Add(string name, byte value) => AddCore(name, OracleDbType.Byte, value);
    public clsOracleParams Add(string name, byte? value) => AddCore(name, OracleDbType.Byte, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, short value) => AddCore(name, OracleDbType.Int16, value);
    public clsOracleParams Add(string name, short? value) => AddCore(name, OracleDbType.Int16, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, int value) => AddCore(name, OracleDbType.Int32, value);
    public clsOracleParams Add(string name, int? value) => AddCore(name, OracleDbType.Int32, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, long value) => AddCore(name, OracleDbType.Int64, value);
    public clsOracleParams Add(string name, long? value) => AddCore(name, OracleDbType.Int64, value ?? (object)DBNull.Value);

    // BinaryFloat/BinaryDouble are IEEE-754, matching C#'s float/double bit-for-bit -
    // preferred over Oracle's decimal-oriented Single/Double NUMBER-based float emulation.
    public clsOracleParams Add(string name, float value) => AddCore(name, OracleDbType.BinaryFloat, value);
    public clsOracleParams Add(string name, float? value) => AddCore(name, OracleDbType.BinaryFloat, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, double value) => AddCore(name, OracleDbType.BinaryDouble, value);
    public clsOracleParams Add(string name, double? value) => AddCore(name, OracleDbType.BinaryDouble, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, decimal value) => AddCore(name, OracleDbType.Decimal, value);
    public clsOracleParams Add(string name, decimal? value) => AddCore(name, OracleDbType.Decimal, value ?? (object)DBNull.Value);

    /// <summary>NUMBER(1), 0/1 - see the class remarks for why (OracleDbType.Boolean is unavailable on the managed driver).</summary>
    public clsOracleParams Add(string name, bool value) => AddCore(name, OracleDbType.Decimal, value ? 1 : 0);
    public clsOracleParams Add(string name, bool? value) => AddCore(name, OracleDbType.Decimal, value is null ? (object)DBNull.Value : (value.Value ? 1 : 0));

    public clsOracleParams Add(string name, string? value) => AddCore(name, OracleDbType.Varchar2, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, char value) => AddCore(name, OracleDbType.Char, value.ToString());
    public clsOracleParams Add(string name, char? value) => AddCore(name, OracleDbType.Char, value?.ToString() ?? (object)DBNull.Value);

    public clsOracleParams Add(string name, DateTime value) => AddCore(name, OracleDbType.Date, value);
    public clsOracleParams Add(string name, DateTime? value) => AddCore(name, OracleDbType.Date, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, DateTimeOffset value) => AddCore(name, OracleDbType.TimeStampTZ, value);
    public clsOracleParams Add(string name, DateTimeOffset? value) => AddCore(name, OracleDbType.TimeStampTZ, value ?? (object)DBNull.Value);
    public clsOracleParams Add(string name, TimeSpan value) => AddCore(name, OracleDbType.IntervalDS, value);
    public clsOracleParams Add(string name, TimeSpan? value) => AddCore(name, OracleDbType.IntervalDS, value ?? (object)DBNull.Value);
#if NET6_0_OR_GREATER
    public clsOracleParams Add(string name, DateOnly value) => AddCore(name, OracleDbType.Date, value.ToDateTime(TimeOnly.MinValue));
    public clsOracleParams Add(string name, DateOnly? value) => AddCore(name, OracleDbType.Date, value is null ? (object)DBNull.Value : value.Value.ToDateTime(TimeOnly.MinValue));
    // No TimeOnly overload: Oracle has no native time-of-day type (only DATE/TIMESTAMP, both full datetimes).
#endif

    /// <summary>Stored as 16-byte RAW (Oracle has no native GUID/UUID type).</summary>
    public clsOracleParams Add(string name, Guid value) => AddCore(name, OracleDbType.Raw, value.ToByteArray());
    public clsOracleParams Add(string name, Guid? value) => AddCore(name, OracleDbType.Raw, value?.ToByteArray() ?? (object)DBNull.Value);

    public clsOracleParams Add(string name, byte[]? value) => AddCore(name, OracleDbType.Blob, value ?? (object)DBNull.Value);

    #region Output Parameters

    public clsOracleParams AddOutput(string name, OracleDbType type)
    {
        var p = new OracleParameter(N(name), type) { Direction = System.Data.ParameterDirection.Output };
        AddInternal(p);
        return this;
    }

    public clsOracleParams AddOutput(string name, OracleDbType type, int size)
    {
        var p = new OracleParameter(N(name), type) { Direction = System.Data.ParameterDirection.Output, Size = size };
        AddInternal(p);
        return this;
    }

    /// <summary>
    /// Oracle-specific: an OUT SYS_REFCURSOR parameter - the standard way a stored
    /// procedure returns a result set on Oracle (unlike SQL Server/MySQL/PostgreSQL, which
    /// return result sets implicitly). Bind this, then pass CommandType.StoredProcedure
    /// through IStoredProcedureReadExecuter as usual; the generated mapper reads whatever
    /// result set(s) the procedure produces exactly as it would for any other provider.
    /// </summary>
    public clsOracleParams AddRefCursorOutput(string name)
    {
        var p = new OracleParameter(N(name), OracleDbType.RefCursor) { Direction = System.Data.ParameterDirection.Output };
        AddInternal(p);
        return this;
    }

    #endregion

    /// <summary>Reflection-based convenience for building parameters from an existing object's public properties. Opt-in only - every other Add overload is reflection-free.</summary>
    public clsOracleParams AddObject(object obj, bool ignoreNull = false)
    {
        foreach (var prop in obj.GetType().GetProperties())
        {
            var val = prop.GetValue(obj);
            if (ignoreNull && val is null) continue;
            Add(prop.Name, val);
        }
        return this;
    }

    public clsOracleParams AddDictionary(IDictionary<string, object?> dict)
    {
        foreach (var kv in dict) Add(kv.Key, kv.Value);
        return this;
    }

    public clsOracleParams Add<T>(string name, T value) => AddCore(name, OracleDbType.Varchar2, value?.ToString() ?? (object)DBNull.Value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private clsOracleParams AddCore(string name, OracleDbType type, object value)
    {
        AddInternal(new OracleParameter(N(name), type) { Value = value });
        return this;
    }
}
