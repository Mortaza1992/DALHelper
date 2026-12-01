using System.Runtime.CompilerServices;
using DALHelper.Abstractions;
using DALHelper.Abstractions.Internal;
using DALHelper.Core.Execution;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.SqlServer;

/// <summary>
/// Runs once, automatically, the moment this assembly is loaded (before any user code) -
/// this is what makes "just reference DALHelper.Providers.SqlServer" enough for
/// enDbProviderType.SqlServer to work, with no manual registration call anywhere.
/// Registers once with clsDbProviderRegistry so clsDatabaseProvider works, since SQL
/// Server supports stored procedures like every other currently-registered provider.
/// </summary>
internal static class clsSqlServerModuleInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var connectionFactory = new clsSqlServerConnectionFactory();
        var parameterReader = new clsDefaultParameterReader();
        var parameterBinder = new clsDefaultParameterBinder("@");
        // SqlException genuinely implements DbException.IsTransient - see
        // clsDbExceptionTransientErrorClassifier's remarks - so the shared default suffices.
        var transientErrorClassifier = new clsDbExceptionTransientErrorClassifier();

        clsDbProviderRegistry.Register(enDbProviderType.SqlServer, new clsDbProviderRegistration(
            CreateExecuterFactory: (cs, retry, logger) => new clsSqlServerCreateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            ReadExecuterFactory: (cs, retry, logger) => new clsSqlServerReadExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            UpdateExecuterFactory: (cs, retry, logger) => new clsSqlServerUpdateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            DeleteExecuterFactory: (cs, retry, logger) => new clsSqlServerDeleteExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            // باني باراميتر جديد بكل استدعاء لخاصية clsDatabaseProvider.Params حتى لا تتراكم قيم استدعاء سابق
            ParamsFactory: () => new clsSqlParams()));
    }
}
