using DALHelper.Core.Execution;

namespace DALHelper.Providers.MySql;

internal sealed class clsMySqlCreateExecuter : absCreateExecuterBase
{
    public clsMySqlCreateExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsMySqlReadExecuter : absReadExecuterBase
{
    public clsMySqlReadExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsMySqlUpdateExecuter : absUpdateExecuterBase
{
    public clsMySqlUpdateExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}

internal sealed class clsMySqlDeleteExecuter : absDeleteExecuterBase
{
    public clsMySqlDeleteExecuter(clsExecuterDependencies deps) : base(deps)
    {
    }
}
