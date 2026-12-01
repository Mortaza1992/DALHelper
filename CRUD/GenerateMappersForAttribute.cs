using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

// ============================================================================
// وصف الملف
// يحتوي هذا الملف على العناصر الاساسية المشتركة لمكتبة
// DBHelper
// وهي السمات المستخدمة في توليد المابرز وقت البناء
// والتعدادات والسجلات ونموذج الطلب
// وجميع الواجهات التي تعتمد عليها بقية اجزاء المكتبة
// مثل واجهة المنفذ والمسجل وسياسة اعادة المحاولة وباني الاستعلامات
// ============================================================================

namespace DBHelper
{
    #region =============================( السمات )=============================

    /// <summary>
    /// سمة توضع على فئة المستودع لتوليد المابرز وقت البناء
    /// GenerateMappersForAttribute
    /// عند تمرير أنواع يتم توليد مابرز لها فقط
    /// وعند عدم تمرير أنواع يتم اكتشاف الأنواع تلقائيا من عمليات CRUD
    /// </summary>
    /// <example>
    /// <code>
    /// // اكتشاف تلقائي
    /// [GenerateMappersFor()]
    /// public partial class rCustomerRepository { }
    ///
    /// // تحديد يدوي
    /// [GenerateMappersFor(typeof(Customer), typeof(Order))]
    /// public partial class rCustomerRepository { }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class GenerateMappersForAttribute : Attribute
    {
        /// <summary>انواع الكيانات المطلوب توليد مابر لها او مصفوفة فارغة للاكتشاف التلقائي</summary>
        public Type[] Types { get; }

        /// <summary>ينشئ السمة بقائمة الانواع الاختيارية</summary>
        /// <param name="types">انواع الكيانات او لا شيء للاكتشاف التلقائي</param>
        public GenerateMappersForAttribute(params Type[] types)
        {
            ArgumentNullException.ThrowIfNull(types);
            Types = types;
        }
    }

    /// <summary>
    /// سمة اسم العمود في قاعدة البيانات
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class ColumnAttribute : Attribute
    {
        /// <summary>اسم العمود</summary>
        public string Name { get; }

        /// <summary>ينشئ السمة باسم العمود</summary>
        public ColumnAttribute(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Name = name;
        }
    }

    /// <summary>
    /// سمة تستثني الخاصية من التوليد
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class NotMappedAttribute : Attribute { }

    #endregion

    #region =============================( التعدادات والسجلات )=============================

    /// <summary>مستوى خطورة رسالة السجل</summary>
    public enum enLogLevel : byte
    {
        /// <summary>رسالة تصحيح</summary>
        Debug = 0,

        /// <summary>رسالة معلومات</summary>
        Info = 1,

        /// <summary>رسالة تحذير</summary>
        Warning = 2,

        /// <summary>رسالة خطأ</summary>
        Error = 3,

        /// <summary>رسالة خطأ حرج</summary>
        Critical = 4
    }

    /// <summary>
    /// سجل رسالة واحدة
    /// recLogEntry
    /// </summary>
    /// <param name="Timestamp">وقت الرسالة</param>
    /// <param name="Level">مستوى الخطورة</param>
    /// <param name="Category">فئة الرسالة</param>
    /// <param name="Title">عنوان الرسالة</param>
    /// <param name="Message">نص الرسالة</param>
    /// <param name="Exception">الاستثناء المرتبط ان وجد</param>
    public readonly record struct recLogEntry(
        DateTimeOffset Timestamp, enLogLevel Level, string Category,
        string Title, string Message, Exception? Exception = null);

    /// <summary>
    /// نموذج طلب تنفيذ استعلام
    /// dtoSqlRequest
    /// يحمل نص الاستعلام ومعاملاته ونوعه وعدد محاولات الاعادة
    /// </summary>
    /// <param name="Query">نص الاستعلام او اسم الاجراء المخزن</param>
    /// <param name="Parameters">المعاملات</param>
    /// <param name="Type">نوع الامر</param>
    /// <param name="RetryAttempts">عدد المحاولات</param>
    /// <param name="RetryDelayMs">التاخير الاساسي بين المحاولات بالميلي ثانية</param>
    public sealed record dtoSqlRequest(
        string Query, SqlParams? Parameters = null,
        CommandType Type = CommandType.StoredProcedure,
        byte RetryAttempts = 5, ushort RetryDelayMs = 500);

    #endregion

    #region =============================( الواجهات )=============================

    #region ------------------( واجهات التسجيل )------------------

    /// <summary>
    /// واجهة وجهة كتابة السجلات
    /// ILogSink
    /// </summary>
    public interface ILogSink
    {
        /// <summary>يكتب سجلا واحدا</summary>
        /// <param name="entry">السجل</param>
        /// <param name="ct">رمز الالغاء</param>
        ValueTask WriteAsync(recLogEntry entry, CancellationToken ct = default);
    }

    /// <summary>
    /// واجهة مسجل الاخطاء
    /// IErrorLogger
    /// </summary>
    public interface IErrorLogger
    {
        /// <summary>يسجل رسالة</summary>
        /// <param name="category">الفئة</param>
        /// <param name="title">العنوان</param>
        /// <param name="message">النص</param>
        /// <param name="ex">الاستثناء</param>
        /// <param name="level">المستوى</param>
        void Log(string category, string title, string message, Exception? ex = null, enLogLevel level = enLogLevel.Error);

        /// <summary>يسجل محاولة اعادة بسبب خطأ عابر</summary>
        /// <param name="operation">اسم العملية</param>
        /// <param name="attempt">رقم المحاولة</param>
        /// <param name="delayMs">التاخير القادم</param>
        /// <param name="ex">الاستثناء</param>
        void LogTransient(string operation, int attempt, int delayMs, Exception ex)
            => Log("Transient", operation, $"attempt {attempt}, retry in {delayMs}ms: {ex.Message}", ex, enLogLevel.Warning);
    }

    #endregion

    #region ------------------( واجهات الاعدادات )------------------

    /// <summary>
    /// واجهة مزود نص الاتصال
    /// IConnectionStringProvider
    /// </summary>
    public interface IConnectionStringProvider
    {
        /// <summary>يعيد نص الاتصال</summary>
        string GetConnectionString();
    }

    /// <summary>
    /// واجهة مخزن اعدادات التطبيق
    /// IAppSettingsStore
    /// </summary>
    public interface IAppSettingsStore
    {
        /// <summary>يقرأ نص اتصال بالاسم</summary>
        /// <param name="name">اسم الاتصال</param>
        /// <returns>النص او فارغ اذا لم يوجد</returns>
        string? GetConnectionString(string name);

        /// <summary>يضمن وجود قيمة افتراضية لنص اتصال</summary>
        /// <param name="name">اسم الاتصال</param>
        /// <param name="defaultValue">القيمة الافتراضية</param>
        void EnsureDefault(string name, string defaultValue);
    }

    #endregion

    #region ------------------( واجهات التنفيذ )------------------

    /// <summary>
    /// واجهة سياسة اعادة المحاولة
    /// IRetryPolicy
    /// </summary>
    public interface IRetryPolicy
    {
        /// <summary>ينفذ عملية مع اعادة المحاولة عند الاخطاء العابرة</summary>
        /// <param name="operation">العملية</param>
        /// <param name="operationName">اسم العملية للتسجيل</param>
        /// <param name="maxAttempts">اقصى عدد محاولات</param>
        /// <param name="baseDelayMs">التاخير الاساسي</param>
        /// <param name="ct">رمز الالغاء</param>
        /// <returns>نتيجة العملية</returns>
        Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, string operationName,
            byte maxAttempts = 5, ushort baseDelayMs = 500, CancellationToken ct = default);
    }

    /// <summary>
    /// واجهة باني استعلامات الدفعات
    /// ISqlQueryBuilder
    /// </summary>
    public interface ISqlQueryBuilder
    {
        /// <summary>يبني استعلام اضافة عدة صفوف</summary>
        string BuildInsert(string tableName, IReadOnlyList<string> columns, int rowCount);

        /// <summary>يبني استعلام تحديث عدة صفوف</summary>
        string BuildUpdate(string tableName, IReadOnlyList<string> setColumns, string whereColumn, int idCount);

        /// <summary>يبني استعلام حذف عدة صفوف بالمعرفات</summary>
        string BuildDeleteByIds(string tableName, string columnName, int idCount);

        /// <summary>يحمي اسم الجدول او العمود بالاقواس المربعة</summary>
        string Sanitize(string name);
    }

    /// <summary>
    /// واجهة منفذ الاستعلامات
    /// ISqlExecutor
    /// كل دوال التنفيذ ترجع زوجا يبين نجاح التنفيذ ثم البيانات
    /// </summary>
    public interface ISqlExecutor
    {
        #region ------------------( القيم والصفوف )------------------

        /// <summary>ينفذ استعلاما ويعيد القيمة الاولى</summary>
        Task<(bool ok, T? data)> ExecuteScalarAsync<T>(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null);

        /// <summary>ينفذ امرا ويعيد عدد الصفوف المتاثرة</summary>
        Task<(bool ok, int? rows)> ExecuteNonQueryAsync(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null);

        /// <summary>يقرأ صفا واحدا بواسطة مابر</summary>
        Task<(bool ok, T? data)> ExecuteSingleAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default, SqlCredential? sqlCredential = null) where T : class;

        /// <summary>يقرأ كل الصفوف بواسطة مابر</summary>
        Task<(bool ok, List<T>? data)> ExecuteReaderAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default, SqlCredential? sqlCredential = null) where T : class;

        /// <summary>يقرأ النتيجة في جدول بيانات</summary>
        Task<(bool ok, DataTable? data)> ExecuteDataTableAsync(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null);

        /// <summary>يقرأ عدة نتائج في جداول مسماة</summary>
        Task<(bool ok, Dictionary<string, DataTable>? data)> ExecuteTablesByNameAsync(dtoSqlRequest req, IReadOnlyList<string> tableNames, CancellationToken ct = default, SqlCredential? sqlCredential = null);

        /// <summary>ينفذ مجموعة اوامر داخل معاملة واحدة</summary>
        Task<(bool ok, bool? success)> ExecuteTransactionAsync(IReadOnlyList<dtoSqlRequest> commands, CancellationToken ct = default, SqlCredential? sqlCredential = null);

        /// <summary>يقرأ عمودا واحدا كقائمة</summary>
        Task<(bool ok, List<T>? data)> ExecuteColumnAsync<T>(dtoSqlRequest req, string columnName, CancellationToken ct = default, SqlCredential? sqlCredential = null);

        /// <summary>يقرأ الصفوف في قاموس بمفتاح وقيمة</summary>
        Task<(bool ok, Dictionary<TKey, TValue>? data)> ExecuteDictionaryAsync<TKey, TValue>(
            dtoSqlRequest req, Func<SqlDataReader, TKey> keyMapper, Func<SqlDataReader, TValue> valueMapper,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where TKey : notnull where TValue : class;

        #endregion

        #region ------------------( النتائج المتعددة )------------------

        /// <summary>يقرأ نتيجتين متتاليتين</summary>
        Task<(bool ok, List<T1>? a, List<T2>? b)> ExecuteResultsAsync<T1, T2>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class;

        /// <summary>يقرأ ثلاث نتائج متتالية</summary>
        Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c)> ExecuteResultsAsync<T1, T2, T3>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class;

        /// <summary>يقرأ اربع نتائج متتالية</summary>
        Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d)> ExecuteResultsAsync<T1, T2, T3, T4>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
            Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class where T4 : class;

        /// <summary>يقرأ خمس نتائج متتالية</summary>
        Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d, List<T5>? e)> ExecuteResultsAsync<T1, T2, T3, T4, T5>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
            Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4, Func<SqlDataReader, T5> m5,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class where T4 : class where T5 : class;

        #endregion

        #region ------------------( شجرة الاب والابناء )------------------

        /// <summary>يقرأ الاباء ثم ابناء من نوع واحد ويربطهم بالمفاتيح</summary>
        Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild> childMapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild : class;

        /// <summary>يقرأ الاباء ثم ابناء من نوعين ويربطهم بالمفاتيح</summary>
        Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class;

        /// <summary>يقرأ الاباء ثم ابناء من ثلاثة انواع ويربطهم بالمفاتيح</summary>
        Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class;

        /// <summary>يقرأ الاباء ثم ابناء من اربعة انواع ويربطهم بالمفاتيح</summary>
        Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<SqlDataReader, TChild4> child4Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class;

        /// <summary>يقرأ الاباء ثم ابناء من خمسة انواع ويربطهم بالمفاتيح</summary>
        Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<SqlDataReader, TChild4> child4Mapper,
            Func<SqlDataReader, TChild5> child5Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            Func<TChild5, object?> child5ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class;

        #endregion
    }

    #endregion

    #endregion
}
