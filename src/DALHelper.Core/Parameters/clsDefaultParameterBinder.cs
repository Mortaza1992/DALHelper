using System.Data.Common;
using DALHelper.Abstractions;

namespace DALHelper.Core.Parameters;

/// <summary>
/// يربط مجموعة باراميتر موحدة على أمر ما لا يعتمد على مزود معين عمدا لأن دالة إنشاء الباراميتر بالأمر نفسه ترجع النوع الصحيح للمزود تلقائيا فقط بادئة اسم الباراميتر تختلف وهذه تاتي من تسجيل كل مزود
/// </summary>
internal sealed class clsDefaultParameterBinder : IDbParameterBinder
{
    private readonly string _parameterPrefix;

    public clsDefaultParameterBinder(string parameterPrefix)
    {
        _parameterPrefix = parameterPrefix;
    }

    public void Bind(DbCommand command, IReadOnlyList<DbParameterValue> parameters)
    {
        foreach (var parameter in parameters)
        {
            var dbParameter = command.CreateParameter();
            dbParameter.ParameterName = parameter.Name.StartsWith(_parameterPrefix, StringComparison.Ordinal)
                ? parameter.Name
                : _parameterPrefix + parameter.Name;
            dbParameter.Value = parameter.Value ?? DBNull.Value;
            command.Parameters.Add(dbParameter);
        }
    }
}
