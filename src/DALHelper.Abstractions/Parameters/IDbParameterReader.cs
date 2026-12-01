namespace DALHelper.Abstractions;

/// <summary>
/// يقرا كائن باراميتر مقدم من المستدعي سواء نوع مجهول أو كائن عادي أو قاموس ويحوله لمجموعة باراميتر موحدة لا تعتمد على مزود معين
/// </summary>
public interface IDbParameterReader
{
    IReadOnlyList<DbParameterValue> Read(object? parameters);
}
