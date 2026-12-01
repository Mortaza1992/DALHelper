using System.Data.Common;
using DALHelper.Abstractions;

namespace DALHelper.Providers.Oracle;

/// <summary>
/// Oracle-specific <see cref="IDbParameterBinder"/> for the anonymous-object parameter
/// path (<c>new { UserId = userId }</c>). Unlike SQL Server/MySQL/PostgreSQL - where
/// <c>DbParameter.ParameterName</c> conventionally includes its "@" prefix - ODP.NET
/// expects <c>OracleParameter.ParameterName</c> to be the *bare* name with no leading
/// colon; the colon is used only in the SQL/PL-SQL text itself (<c>:Name</c>), and ODP.NET
/// supplies it automatically when matching by name (<c>OracleCommand.BindByName</c>, which
/// <see cref="clsOracleConnectionFactory.ConfigureCommand"/> already forces on). Reusing the
/// generic <see cref="DALHelper.Core.Parameters.clsDefaultParameterBinder"/> here with a
/// ":" prefix would incorrectly add the colon to <c>ParameterName</c> itself.
/// </summary>
internal sealed class clsOracleParameterBinder : IDbParameterBinder
{
    public void Bind(DbCommand command, IReadOnlyList<DbParameterValue> parameters)
    {
        foreach (var parameter in parameters)
        {
            var dbParameter = command.CreateParameter();
            dbParameter.ParameterName = parameter.Name.TrimStart(':');
            dbParameter.Value = parameter.Value ?? DBNull.Value;
            command.Parameters.Add(dbParameter);
        }
    }
}
