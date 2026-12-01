using System.Data.Common;
using Npgsql;
using DALHelper.Abstractions;

namespace DALHelper.Providers.PostgreSQL;

internal sealed class clsPostgreSqlConnectionFactory : IDbConnectionFactory
{
    public string ProviderName => nameof(enDbProviderType.PostgreSql);

    // Npgsql maps CommandType.StoredProcedure onto PostgreSQL functions.
    public bool SupportsStoredProcedures => true;

    public DbConnection CreateConnection(string connectionString) => new NpgsqlConnection(connectionString);

    public void ConfigureCommand(DbCommand command)
    {
        // No PostgreSQL-specific command configuration is required.
    }
}
