namespace DALHelper.Abstractions;

/// <summary>
/// واجهة علامة ينفذها كل باني باراميتر خاص بمزود مثل clsSqlParams و clsMySqlParams و clsNpgsqlParams و clsOracleParams
/// لا تحمل أي عضو فيها الغرض منها فقط السماح بالتعرف على أن هذا أحد باني الباراميتر المخصصين بدون الاعتماد على شكل absBaseParams العام
/// </summary>
public interface IParams
{
}
