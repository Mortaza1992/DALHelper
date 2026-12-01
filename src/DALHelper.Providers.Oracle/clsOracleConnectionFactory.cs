using System.Data.Common;
using Oracle.ManagedDataAccess.Client;
using DALHelper.Abstractions;

namespace DALHelper.Providers.Oracle;

internal sealed class clsOracleConnectionFactory : IDbConnectionFactory
{
    public string ProviderName => nameof(enDbProviderType.Oracle);

    public bool SupportsStoredProcedures => true;

    public DbConnection CreateConnection(string connectionString) => new OracleConnection(connectionString);

    public void ConfigureCommand(DbCommand command)
    {
        // Oracle's driver matches parameters positionally by default, which silently
        // breaks the moment a parameter is skipped/reordered. BindByName makes it match
        // by the ":name" placeholders actually used in the SQL/PL-SQL text instead - this
        // is the single most common Oracle ADO.NET footgun, so the provider forces it on.
        if (command is OracleCommand oracleCommand)
        {
            oracleCommand.BindByName = true;
        }
    }
}
