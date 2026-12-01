using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using DALHelper.Benchmark.Wpf.Entities;

namespace DALHelper.Benchmark.Wpf.Repositories;

/// <summary>
/// نفس السيناريوهات الستة لكن عبر دابر مباشرة بدون أي طبقة من داتاهيلبر
/// كل استدعاء هنا مكتوب يدويا بأفضل ممارسات دابر المعروفة نفسها بما فيها التجميع اليدوي عبر قواميس لاستراتيجية الجوين فدابر لا يفعل هذا تلقائيا إطلاقا وهذه نقطة معروفة جيدا لمن يستخدمه لعلاقات واحد لمتعدد
/// نفس نصوص الإجراءات المخزنة بالضبط تُستدعى من الجهتين لضمان مقارنة عادلة فالفرق الوحيد هو طبقة التنفيذ والتعيين لا الاستعلام نفسه
/// </summary>
public sealed class clsDapperBenchmarkRepository
{
    private readonly string _connectionString;

    public clsDapperBenchmarkRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    private SqlConnection CreateConnection() => new(_connectionString);

    /// <summary>السيناريو الأول</summary>
    public async Task<int> GetChildrenCountAsync()
    {
        using var connection = CreateConnection();
        return await connection.ExecuteScalarAsync<int>("usp_GetChildrenCount", commandType: CommandType.StoredProcedure);
    }

    /// <summary>السيناريو الثاني</summary>
    public async Task<clsParentRow?> GetParentByIdAsync(int parentId)
    {
        using var connection = CreateConnection();
        return await connection.QueryFirstOrDefaultAsync<clsParentRow>(
            "usp_GetParentById", new { ParentId = parentId }, commandType: CommandType.StoredProcedure);
    }

    /// <summary>السيناريو الثالث</summary>
    public async Task<clsGrandParent?> GetFamilyByIdViaJoinAsync(int grandParentId)
    {
        using var connection = CreateConnection();
        var result = await QueryFamiliesViaJoinAsync(connection, "usp_GetFamilyByIdViaJoin", new { GrandParentId = grandParentId });
        return result.Count > 0 ? result[0] : null;
    }

    /// <summary>السيناريو الرابع</summary>
    public async Task<clsGrandParent?> GetFamilyByIdViaNextResultAsync(int grandParentId)
    {
        using var connection = CreateConnection();
        var result = await QueryFamiliesViaNextResultAsync(connection, "usp_GetFamilyByIdViaNextResult", new { GrandParentId = grandParentId });
        return result.Count > 0 ? result[0] : null;
    }

    /// <summary>السيناريو الخامس</summary>
    public async Task<List<clsGrandParent>> GetAllFamiliesViaJoinAsync()
    {
        using var connection = CreateConnection();
        return await QueryFamiliesViaJoinAsync(connection, "usp_GetAllFamiliesViaJoin", param: null);
    }

    /// <summary>السيناريو السادس</summary>
    public async Task<List<clsGrandParent>> GetAllFamiliesViaNextResultAsync()
    {
        using var connection = CreateConnection();
        return await QueryFamiliesViaNextResultAsync(connection, "usp_GetAllFamiliesViaNextResult", param: null);
    }

    // ------------------------------------------------------------------
    // تجميع يدوي بقواميس مطابق تماما لما يولده داتاهيلبر آليا دابر لا يفعل هذا بنفسه إطلاقا
    // ويحتاج IsDBNull يدويا لو كان الجوين LEFT JOIN لكن هنا INNER JOIN فكل صف مضمون اكتماله دائما
    // ------------------------------------------------------------------

    private static async Task<List<clsGrandParent>> QueryFamiliesViaJoinAsync(SqlConnection connection, string sql, object? param)
    {
        var grandParentIndex = new Dictionary<int, clsGrandParent>();
        var parentIndex = new Dictionary<int, clsParent>();
        var order = new List<clsGrandParent>();

        await connection.QueryAsync<clsGrandParent, clsParent, clsChild, clsGrandParent>(
            sql,
            (gp, p, c) =>
            {
                if (!grandParentIndex.TryGetValue(gp.GrandParentId, out var gpEntry))
                {
                    gpEntry = gp;
                    grandParentIndex[gpEntry.GrandParentId] = gpEntry;
                    order.Add(gpEntry);
                }

                if (!parentIndex.TryGetValue(p.ParentId, out var pEntry))
                {
                    pEntry = p;
                    parentIndex[pEntry.ParentId] = pEntry;
                    gpEntry.Parents.Add(pEntry);
                }

                pEntry.Children.Add(c);

                return gpEntry;
            },
            param: param,
            splitOn: "ParentId,ChildId",
            commandType: CommandType.StoredProcedure);

        return order;
    }

    private static async Task<List<clsGrandParent>> QueryFamiliesViaNextResultAsync(SqlConnection connection, string sql, object? param)
    {
        using var multi = await connection.QueryMultipleAsync(sql, param, commandType: CommandType.StoredProcedure);

        var grandParents = (await multi.ReadAsync<clsGrandParent>()).ToList();
        var parents = (await multi.ReadAsync<clsParent>()).ToList();
        var children = (await multi.ReadAsync<clsChild>()).ToList();

        var childrenByParent = children.GroupBy(c => c.ParentId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var parent in parents)
        {
            if (childrenByParent.TryGetValue(parent.ParentId, out var ownChildren))
                parent.Children = ownChildren;
        }

        var parentsByGrandParent = parents.GroupBy(p => p.GrandParentId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var grandParent in grandParents)
        {
            if (parentsByGrandParent.TryGetValue(grandParent.GrandParentId, out var ownParents))
                grandParent.Parents = ownParents;
        }

        return grandParents;
    }
}
