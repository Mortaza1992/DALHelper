using System.Data.Common;
using Oracle.ManagedDataAccess.Client;
using DALHelper.Abstractions;

namespace DALHelper.Providers.Oracle;

/// <summary>
/// Oracle-specific <see cref="ITransientErrorClassifier"/>. Unlike SQL Server, MySQL,
/// and PostgreSQL, ODP.NET's <c>OracleException</c> does not participate in the
/// cross-provider <c>DbException.IsTransient</c> initiative (dotnet/runtime#34817) - it
/// inherits the base <see cref="DbException.IsTransient"/> property but never overrides it,
/// so it would always report <c>false</c> even for an obviously transient connection
/// failure. This classifier falls back to a well-known set of transient ORA- error codes
/// (connection/listener/timeout/deadlock conditions) instead, while still checking
/// <see cref="DbException.IsTransient"/> first in case a future ODP.NET version adds
/// proper support.
/// </summary>
internal sealed class clsOracleTransientErrorClassifier : ITransientErrorClassifier
{
    private static readonly HashSet<int> KnownTransientOracleErrorCodes = new()
    {
        12170, // TNS: Connect timeout occurred
        12541, // TNS: no listener
        12543, // TNS: destination host unreachable
        12571, // TNS: packet writer failure
        12569, // TNS: packet checksum failure
        3113,  // end-of-file on communication channel
        3114,  // not connected to ORACLE
        1033,  // ORACLE initialization or shutdown in progress
        1034,  // ORACLE not available
        1089,  // immediate shutdown in progress
        60,    // deadlock detected while waiting for resource
        54,    // resource busy and acquire with NOWAIT specified
        30006, // resource busy; acquire with WAIT timeout expired
    };

    public bool IsTransient(Exception exception)
    {
        if (exception is DbException { IsTransient: true })
            return true;

        return exception is OracleException oracleException
               && KnownTransientOracleErrorCodes.Contains(oracleException.Number);
    }
}
