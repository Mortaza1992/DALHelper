using DALHelper.Core.Execution;

namespace DALHelper.Providers.PostgreSQL;

internal sealed class clsPostgreSqlCreateExecuter : absCreateExecuterBase
{
    public clsPostgreSqlCreateExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsPostgreSqlReadExecuter : absReadExecuterBase
{
    public clsPostgreSqlReadExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsPostgreSqlUpdateExecuter : absUpdateExecuterBase
{
    public clsPostgreSqlUpdateExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsPostgreSqlDeleteExecuter : absDeleteExecuterBase
{
    public clsPostgreSqlDeleteExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}
