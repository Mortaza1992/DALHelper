using System.Runtime.CompilerServices;
using DALHelper.Abstractions;
using DALHelper.Abstractions.Internal;
using DALHelper.Core.Execution;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.PostgreSQL;

internal static class clsPostgreSqlModuleInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var connectionFactory = new clsPostgreSqlConnectionFactory();
        var parameterReader = new clsDefaultParameterReader();
        var parameterBinder = new clsDefaultParameterBinder("@");
        // PostgresException genuinely implements DbException.IsTransient, so the shared default suffices.
        var transientErrorClassifier = new clsDbExceptionTransientErrorClassifier();

        clsDbProviderRegistry.Register(enDbProviderType.PostgreSql, new clsDbProviderRegistration(
            CreateExecuterFactory: (cs, retry, logger) => new clsPostgreSqlCreateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            ReadExecuterFactory: (cs, retry, logger) => new clsPostgreSqlReadExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            UpdateExecuterFactory: (cs, retry, logger) => new clsPostgreSqlUpdateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            DeleteExecuterFactory: (cs, retry, logger) => new clsPostgreSqlDeleteExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            // باني باراميتر جديد بكل استدعاء لخاصية clsDatabaseProvider.Params حتى لا تتراكم قيم استدعاء سابق
            ParamsFactory: () => new clsNpgsqlParams()));
    }
}
