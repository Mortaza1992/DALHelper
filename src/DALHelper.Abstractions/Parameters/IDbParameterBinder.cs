using System.Data.Common;

namespace DALHelper.Abstractions;

/// <summary>
/// يطبق مجموعة باراميتر موحدة على أمر خاص بمزود ما ويتعامل مع اصطلاح بادئة اسم الباراميتر لذلك المزود مثل ات أو نقطتين
/// </summary>
public interface IDbParameterBinder
{
    void Bind(DbCommand command, IReadOnlyList<DbParameterValue> parameters);
}
