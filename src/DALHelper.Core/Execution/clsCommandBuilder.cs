using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>مساعد مشترك حتى تبني كل قواعد المنفذات الأوامر بنفس الطريقة</summary>
internal static class clsCommandBuilder
{
    public static DbCommand Create(
        DbConnection connection,
        string sql,
        object? parameters,
        CommandType commandType,
        IDbParameterReader parameterReader,
        IDbParameterBinder parameterBinder,
        IDbConnectionFactory connectionFactory)
    {
        // حماية احتياطية فقط الفرض الأساسي الآن هو نظام الأنواع نفسه
        // هذا فقط يحمي من تنفيذ مخصص مستقبلي لواجهة مصنع الاتصال يخطئ بهذا الشرط
        if (commandType == CommandType.StoredProcedure && !connectionFactory.SupportsStoredProcedures)
        {
            throw new NotSupportedException(
                $"Provider '{connectionFactory.ProviderName}' does not support " +
                $"{nameof(CommandType)}.{nameof(CommandType.StoredProcedure)}. " +
                "Use CommandType.Text instead for this provider.");
        }

        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandType = commandType;

        if (parameters is IEnumerable<DbParameter> preBuiltParameters)
        {
            // المستدعي بنى مسبقا باراميتر كاملة النوع خاصة بالمزود
            // تربط مباشرة بدون المرور بمسار القراءة العام حتى لا تضيع خصائص مثل الدقة والاتجاه
            foreach (var parameter in preBuiltParameters)
            {
                command.Parameters.Add(parameter);
            }
        }
        else
        {
            var normalizedParameters = parameterReader.Read(parameters);
            parameterBinder.Bind(command, normalizedParameters);
        }

        connectionFactory.ConfigureCommand(command);

        return command;
    }
}

