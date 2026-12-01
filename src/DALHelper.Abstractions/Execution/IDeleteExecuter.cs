using System.Data;

namespace DALHelper.Abstractions;

/// <summary>
/// ينفذ عمليات الحذف يقبل نوع الأمر صراحة نوع الأمر افتراضيا إجراء مخزن CommandType.StoredProcedure
/// راجع ملاحظات ICreateExecuter لشرح تفصيلي لسبب دمج الطبقتين هنا بواجهة واحدة
/// </summary>
public interface IDeleteExecuter
{
    Task<clsDbResult<int>> ExecuteAsync(
        string sql,
        object? parameters,
        CommandType commandType = CommandType.StoredProcedure,
        CancellationToken cancellationToken = default);
}
