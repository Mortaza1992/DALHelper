using DALHelper.Abstractions;
using DALHelper.Benchmark.Wpf.Entities;

namespace DALHelper.Benchmark.Wpf.Repositories;

/// <summary>
/// مستودع مخصص فقط لأغراض هذه المقارنة يغطي السيناريوهات الستة كلها سكالار وصف واحد وهرمية واحدة عبر جوين ونكست ريزلت وقائمة هرميات عبر جوين ونكست ريزلت
/// كل الاستدعاءات هنا إجراءات مخزنة حصرا بالقيمة الافتراضية CommandType.StoredProcedure بلا أي تمرير صريح فلا حاجة له هنا
/// </summary>
[clsGenerateMapper(enDbProviderType.SqlServer)]
public partial class clsBenchmarkRepository
{
    private readonly IReadExecuter _reader;

    public clsBenchmarkRepository(clsDatabaseProvider provider)
    {
        _reader = provider.Reader;
    }

    /// <summary>السيناريو الأول قيمة سكالار بسيطة عدد كل الأبناء بقاعدة البيانات</summary>
    public Task<clsDbResult<int>> GetChildrenCountAsync(CancellationToken cancellationToken = default) =>
        _reader.ExecuteScalarAsync<int>("usp_GetChildrenCount", parameters: null, cancellationToken: cancellationToken);

    /// <summary>السيناريو الثاني صف واحد بسيط بلا أي هرمية</summary>
    public Task<clsDbResult<clsParentRow>> GetParentByIdAsync(int parentId, CancellationToken cancellationToken = default) =>
        _reader.ExecuteSingleAsync<clsParentRow>("usp_GetParentById", new { ParentId = parentId }, cancellationToken: cancellationToken);

    /// <summary>السيناريو الثالث هرمية جد واحد كامل عبر جوين واحد</summary>
    public Task<clsDbResult<clsGrandParent>> GetFamilyByIdViaJoinAsync(int grandParentId, CancellationToken cancellationToken = default) =>
        _reader.ExecuteSingleAsync<clsGrandParent>("usp_GetFamilyByIdViaJoin", new { GrandParentId = grandParentId }, cancellationToken: cancellationToken);

    /// <summary>السيناريو الرابع نفس هرمية الجد الواحد عبر ثلاث مجموعات نتائج بنكست ريزلت</summary>
    public Task<clsDbResult<clsGrandParent>> GetFamilyByIdViaNextResultAsync(int grandParentId, CancellationToken cancellationToken = default) =>
        _reader.ExecuteMultiResultSetAsync<clsGrandParent>("usp_GetFamilyByIdViaNextResult", new { GrandParentId = grandParentId }, cancellationToken: cancellationToken);

    /// <summary>السيناريو الخامس كل العائلات دفعة واحدة عبر جوين واحد</summary>
    public Task<clsDbResult<List<clsGrandParent>>> GetAllFamiliesViaJoinAsync(CancellationToken cancellationToken = default) =>
        _reader.ExecuteListAsync<clsGrandParent>("usp_GetAllFamiliesViaJoin", parameters: null, cancellationToken: cancellationToken);

    /// <summary>السيناريو السادس كل العائلات دفعة واحدة عبر نكست ريزلت</summary>
    public Task<clsDbResult<List<clsGrandParent>>> GetAllFamiliesViaNextResultAsync(CancellationToken cancellationToken = default) =>
        _reader.ExecuteMultiResultSetListAsync<clsGrandParent>("usp_GetAllFamiliesViaNextResult", parameters: null, cancellationToken: cancellationToken);
}
