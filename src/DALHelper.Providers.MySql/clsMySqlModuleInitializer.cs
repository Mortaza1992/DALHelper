using System.Runtime.CompilerServices;
using DALHelper.Abstractions;
using DALHelper.Abstractions.Internal;
using DALHelper.Core.Execution;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.MySql;

internal static class clsMySqlModuleInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var connectionFactory = new clsMySqlConnectionFactory();
        var parameterReader = new clsDefaultParameterReader();
        var parameterBinder = new clsDefaultParameterBinder("@");
        // MySqlException genuinely implements DbException.IsTransient, so the shared default suffices.
        var transientErrorClassifier = new clsDbExceptionTransientErrorClassifier();

        clsDbProviderRegistry.Register(enDbProviderType.MySql, new clsDbProviderRegistration(
            CreateExecuterFactory: (cs, retry, logger) => new clsMySqlCreateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            ReadExecuterFactory: (cs, retry, logger) => new clsMySqlReadExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            UpdateExecuterFactory: (cs, retry, logger) => new clsMySqlUpdateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            DeleteExecuterFactory: (cs, retry, logger) => new clsMySqlDeleteExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            // باني باراميتر جديد بكل استدعاء لخاصية clsDatabaseProvider.Params حتى لا تتراكم قيم استدعاء سابق
            ParamsFactory: () => new clsMySqlParams()));
    }
}
