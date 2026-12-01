using DALHelper.Core.Execution;

namespace DALHelper.Providers.SqlServer;

// Each of the four executers is a thin, provider-typed subclass over the shared
// DALHelper.Core base classes: the real ADO.NET logic lives once in Core, while each
// provider still gets its own concrete, independently-extensible executer types (OCP).
// Internal: a consumer only ever sees these through the public
// ICreateExecuter/IReadExecuter/IUpdateExecuter/IDeleteExecuter interfaces
// exposed by clsDatabaseProvider.

internal sealed class clsSqlServerCreateExecuter : absCreateExecuterBase
{
    public clsSqlServerCreateExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsSqlServerReadExecuter : absReadExecuterBase
{
    public clsSqlServerReadExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsSqlServerUpdateExecuter : absUpdateExecuterBase
{
    public clsSqlServerUpdateExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsSqlServerDeleteExecuter : absDeleteExecuterBase
{
    public clsSqlServerDeleteExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}
