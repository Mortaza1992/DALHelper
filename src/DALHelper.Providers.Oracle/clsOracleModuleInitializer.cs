using System.Runtime.CompilerServices;
using DALHelper.Abstractions;
using DALHelper.Abstractions.Internal;
using DALHelper.Core.Execution;
using DALHelper.Core.Parameters;

namespace DALHelper.Providers.Oracle;

internal static class clsOracleModuleInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var connectionFactory = new clsOracleConnectionFactory();
        var parameterReader = new clsDefaultParameterReader();
        // Oracle placeholders are conventionally ":name" in SQL text, but ODP.NET expects
        // OracleParameter.ParameterName itself to be the bare name - see
        // clsOracleParameterBinder's remarks for why clsDefaultParameterBinder(":") would be wrong here.
        var parameterBinder = new clsOracleParameterBinder();
        var transientErrorClassifier = new clsOracleTransientErrorClassifier();

        clsDbProviderRegistry.Register(enDbProviderType.Oracle, new clsDbProviderRegistration(
            CreateExecuterFactory: (cs, retry, logger) => new clsOracleCreateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            ReadExecuterFactory: (cs, retry, logger) => new clsOracleReadExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            UpdateExecuterFactory: (cs, retry, logger) => new clsOracleUpdateExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            DeleteExecuterFactory: (cs, retry, logger) => new clsOracleDeleteExecuter(new clsExecuterDependencies(connectionFactory, parameterBinder, parameterReader, transientErrorClassifier, cs, retry, logger)),
            // باني باراميتر جديد بكل استدعاء لخاصية clsDatabaseProvider.Params حتى لا تتراكم قيم استدعاء سابق
            ParamsFactory: () => new clsOracleParams()));
    }
}
