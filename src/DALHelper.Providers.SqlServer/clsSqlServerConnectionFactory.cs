using System.Data.Common;
using Microsoft.Data.SqlClient;
using DALHelper.Abstractions;

namespace DALHelper.Providers.SqlServer;

internal sealed class clsSqlServerConnectionFactory : IDbConnectionFactory
{
    public string ProviderName => nameof(enDbProviderType.SqlServer);

    public bool SupportsStoredProcedures => true;

    public DbConnection CreateConnection(string connectionString) => new SqlConnection(connectionString);

    public void ConfigureCommand(DbCommand command)
    {
        // No SQL Server-specific command configuration is required.
    }
}
