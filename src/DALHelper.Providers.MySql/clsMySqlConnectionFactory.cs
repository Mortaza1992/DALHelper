using System.Data.Common;
using MySqlConnector;
using DALHelper.Abstractions;

namespace DALHelper.Providers.MySql;

internal sealed class clsMySqlConnectionFactory : IDbConnectionFactory
{
    public string ProviderName => nameof(enDbProviderType.MySql);

    public bool SupportsStoredProcedures => true;

    public DbConnection CreateConnection(string connectionString) => new MySqlConnection(connectionString);

    public void ConfigureCommand(DbCommand command)
    {
        // No MySQL-specific command configuration is required.
    }
}
