using System.Data;
using Microsoft.Data.SqlClient;
using DALHelper.Benchmark.Wpf.Entities;

namespace DALHelper.Benchmark.Wpf.Repositories;

/// <summary>
/// نفس السيناريوهات الستة بالضبط لكن عبر ADO.NET الخام مباشرة بلا أي مكتبة إطلاقا لا داتاهيلبر ولا دابر
/// هذا هو خط الأساس النظري الأسرع الممكن أي فرق أداء لصالح داتاهيلبر أو دابر هنا لا يمكن أن يكون سببه إلا الحظ الإحصائي أو خطا بالقياس فلا طبقة تجريد بينهما وبين أدو نت نفسه على الإطلاق
/// كل قراءة هنا تحل أرقام أعمدتها مرة واحدة فقط قبل أي حلقة صفوف بنفس فلسفة التحسين المطبقة بمولد داتاهيلبر تماما حتى تبقى المقارنة عادلة بأفضل نسخة ممكنة من كل الأطراف الثلاثة وليس بأبطأ نسخة أدو نت ممكنة
/// نفس نصوص الإجراءات المخزنة بالضبط تُستدعى من كل الجهات الثلاث فالفرق الوحيد بين الأعمدة الثلاثة بهذه المقارنة هو طبقة التنفيذ والتعيين لا الاستعلام نفسه
/// </summary>
public sealed class clsAdoNetBenchmarkRepository
{
    private readonly string _connectionString;

    public clsAdoNetBenchmarkRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <summary>السيناريو الأول</summary>
    public async Task<int> GetChildrenCountAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = "usp_GetChildrenCount";
        command.CommandType = CommandType.StoredProcedure;

        var value = await command.ExecuteScalarAsync().ConfigureAwait(false);
        return Convert.ToInt32(value);
    }

    /// <summary>السيناريو الثاني</summary>
    public async Task<clsParentRow?> GetParentByIdAsync(int parentId)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = "usp_GetParentById";
        command.CommandType = CommandType.StoredProcedure;
        command.Parameters.Add(new SqlParameter("@ParentId", SqlDbType.Int) { Value = parentId });

        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        if (!await reader.ReadAsync().ConfigureAwait(false))
            return null;

        var parentIdOrd = reader.GetOrdinal("ParentId");
        var grandParentIdOrd = reader.GetOrdinal("GrandParentId");
        var nameOrd = reader.GetOrdinal("Name");

        return new clsParentRow
        {
            ParentId = reader.GetInt32(parentIdOrd),
            GrandParentId = reader.GetInt32(grandParentIdOrd),
            Name = reader.GetString(nameOrd)
        };
    }

    /// <summary>السيناريو الثالث</summary>
    public async Task<clsGrandParent?> GetFamilyByIdViaJoinAsync(int grandParentId)
    {
        var result = await QueryFamiliesViaJoinAsync(
            "usp_GetFamilyByIdViaJoin",
            command => command.Parameters.Add(new SqlParameter("@GrandParentId", SqlDbType.Int) { Value = grandParentId })).ConfigureAwait(false);

        return result.Count > 0 ? result[0] : null;
    }

    /// <summary>السيناريو الرابع</summary>
    public async Task<clsGrandParent?> GetFamilyByIdViaNextResultAsync(int grandParentId)
    {
        var result = await QueryFamiliesViaNextResultAsync(
            "usp_GetFamilyByIdViaNextResult",
            command => command.Parameters.Add(new SqlParameter("@GrandParentId", SqlDbType.Int) { Value = grandParentId })).ConfigureAwait(false);

        return result.Count > 0 ? result[0] : null;
    }

    /// <summary>السيناريو الخامس</summary>
    public Task<List<clsGrandParent>> GetAllFamiliesViaJoinAsync() =>
        QueryFamiliesViaJoinAsync("usp_GetAllFamiliesViaJoin", static _ => { });

    /// <summary>السيناريو السادس</summary>
    public Task<List<clsGrandParent>> GetAllFamiliesViaNextResultAsync() =>
        QueryFamiliesViaNextResultAsync("usp_GetAllFamiliesViaNextResult", static _ => { });

    // ------------------------------------------------------------------
    // تجميع يدوي بقواميس بنفس فكرة داتاهيلبر ودابر تماما لا يوجد أي طريقة لتفاديه
    // حتى بأدو نت الخام فهذا جزء أصيل من مشكلة تحويل صفوف مجوينة لرسم كائنات وليس تفصيلا تقنيا بمكتبة بعينها
    // ------------------------------------------------------------------

    private async Task<List<clsGrandParent>> QueryFamiliesViaJoinAsync(string procedureName, Action<SqlCommand> configureParameters)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = procedureName;
        command.CommandType = CommandType.StoredProcedure;
        configureParameters(command);

        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

        // شكل هذا الجوين الواحد ثابت طوال التنفيذ بالكامل فتحل كل أرقام أعمدته الستة مرة واحدة فقط هنا قبل حلقة الصفوف تماما بنفس فلسفة داتاهيلبر
        var gpIdOrd = reader.GetOrdinal("GrandParentId");
        var gpNameOrd = reader.GetOrdinal("GrandParentName");
        var pIdOrd = reader.GetOrdinal("ParentId");
        var pNameOrd = reader.GetOrdinal("ParentName");
        var cIdOrd = reader.GetOrdinal("ChildId");
        var cNameOrd = reader.GetOrdinal("ChildName");

        var grandParentIndex = new Dictionary<int, clsGrandParent>();
        var parentIndex = new Dictionary<int, clsParent>();
        var order = new List<clsGrandParent>();

        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var grandParentId = reader.GetInt32(gpIdOrd);
            if (!grandParentIndex.TryGetValue(grandParentId, out var grandParent))
            {
                grandParent = new clsGrandParent
                {
                    GrandParentId = grandParentId,
                    GrandParentName = reader.GetString(gpNameOrd)
                };
                grandParentIndex[grandParentId] = grandParent;
                order.Add(grandParent);
            }

            var parentId = reader.GetInt32(pIdOrd);
            if (!parentIndex.TryGetValue(parentId, out var parent))
            {
                parent = new clsParent
                {
                    ParentId = parentId,
                    GrandParentId = grandParentId,
                    ParentName = reader.GetString(pNameOrd)
                };
                parentIndex[parentId] = parent;
                grandParent.Parents.Add(parent);
            }

            parent.Children.Add(new clsChild
            {
                ChildId = reader.GetInt32(cIdOrd),
                ParentId = parentId,
                ChildName = reader.GetString(cNameOrd)
            });
        }

        return order;
    }

    private async Task<List<clsGrandParent>> QueryFamiliesViaNextResultAsync(string procedureName, Action<SqlCommand> configureParameters)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = procedureName;
        command.CommandType = CommandType.StoredProcedure;
        configureParameters(command);

        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

        // مجموعة النتيجة الأولى الأجداد شكلها ثابت طوال حلقتها فقط فتحل أرقام أعمدتها هنا قبلها مباشرة
        var gpIdOrd = reader.GetOrdinal("GrandParentId");
        var gpNameOrd = reader.GetOrdinal("GrandParentName");

        var grandParents = new List<clsGrandParent>();
        var grandParentIndex = new Dictionary<int, clsGrandParent>();

        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var grandParent = new clsGrandParent
            {
                GrandParentId = reader.GetInt32(gpIdOrd),
                GrandParentName = reader.GetString(gpNameOrd)
            };

            grandParents.Add(grandParent);
            grandParentIndex[grandParent.GrandParentId] = grandParent;
        }

        // مجموعة النتيجة الثانية الآباء
        await reader.NextResultAsync().ConfigureAwait(false);

        var pIdOrd = reader.GetOrdinal("ParentId");
        var pGpIdOrd = reader.GetOrdinal("GrandParentId");
        var pNameOrd = reader.GetOrdinal("ParentName");

        var parents = new List<clsParent>();
        var parentIndex = new Dictionary<int, clsParent>();

        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var parent = new clsParent
            {
                ParentId = reader.GetInt32(pIdOrd),
                GrandParentId = reader.GetInt32(pGpIdOrd),
                ParentName = reader.GetString(pNameOrd)
            };

            parents.Add(parent);
            parentIndex[parent.ParentId] = parent;

            if (grandParentIndex.TryGetValue(parent.GrandParentId, out var owner))
                owner.Parents.Add(parent);
        }

        // مجموعة النتيجة الثالثة الأبناء
        await reader.NextResultAsync().ConfigureAwait(false);

        var cIdOrd = reader.GetOrdinal("ChildId");
        var cParentIdOrd = reader.GetOrdinal("ParentId");
        var cNameOrd = reader.GetOrdinal("ChildName");

        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var child = new clsChild
            {
                ChildId = reader.GetInt32(cIdOrd),
                ParentId = reader.GetInt32(cParentIdOrd),
                ChildName = reader.GetString(cNameOrd)
            };

            if (parentIndex.TryGetValue(child.ParentId, out var owner))
                owner.Children.Add(child);
        }

        return grandParents;
    }
}
