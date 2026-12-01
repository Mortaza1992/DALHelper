using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Server;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Xml;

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

// ============================================================================
// وصف الملف
// يحتوي هذا الملف على الفئة
// SqlParams
// وهي قائمة معاملات الاستعلام المغلفة بواجهة سلسة
// تدعم جميع انواع
// SQL Server
// الرقمية والنصية والزمنية والثنائية والمعقدة
// مع معاملات المخرجات والجداول المعرفة من المستخدم
// وتتضمن تحققا اضافيا في وضع التصحيح فقط
// كل دالة اضافة ترجع نفس الكائن للسماح بالتسلسل
// ============================================================================

namespace DBHelper
{
    #region =============================( SqlParams )=============================

    /// <summary>
    /// قائمة معاملات الاستعلام
    /// SqlParams
    /// تحتفظ بالمعاملات بالترتيب وبفهرس بالاسم دون حساسية لحالة الاحرف
    /// وتضيف علامة
    /// @
    /// تلقائيا لاسم المعامل اذا غابت
    /// </summary>
    /// <example>
    /// <code>
    /// var p = new SqlParams()
    ///     .AddInt("Id", 5)
    ///     .AddNullableString("Name", null)
    ///     .AddOutput("Total", SqlDbType.Int);
    /// </code>
    /// </example>
    public sealed class SqlParams : IEnumerable<SqlParameter>
    {
        #region =============================( الحقول )=============================

        /// <summary>قائمة المعاملات بترتيب الاضافة</summary>
        private readonly List<SqlParameter> __list;

        /// <summary>فهرس المعاملات بالاسم</summary>
        private readonly Dictionary<string, SqlParameter> __map;

        #endregion

        #region =============================( البناء والخصائص )=============================

        /// <summary>
        /// ينشئ قائمة معاملات جديدة
        /// </summary>
        /// <param name="capacity">السعة المبدئية المتوقعة</param>
        public SqlParams(uint capacity = 8)
        {
            __list = new List<SqlParameter>((int)capacity);
            __map = new Dictionary<string, SqlParameter>((int)capacity, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>عدد المعاملات</summary>
        public int Count => __list.Count;

        /// <summary>يعيد المعامل بحسب موضعه</summary>
        public SqlParameter this[int index] => __list[index];

        /// <summary>يعيد المعامل بحسب اسمه او فارغ اذا لم يوجد</summary>
        public SqlParameter? this[string name] => __map.TryGetValue(__N(name), out var parameter) ? parameter : null;

        #endregion

        #region =============================( الدوال الخاصة المساعدة )=============================

        #region ------------------( التطبيع والتحقق )------------------

        /// <summary>يضيف علامة المعامل للاسم اذا غابت</summary>
        private static string __N(string name)
        {
#if DEBUG
            // التحقق من ان الاسم غير فارغ
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
#endif
            return name[0] == '@' ? name : "@" + name;
        }

        /// <summary>يتحقق من عدم تكرار الاسم في وضع التصحيح</summary>
        [Conditional("DEBUG")]
        private void __CheckDuplicate(string name)
        {
            // رفض الاسم المضاف مسبقا
            if (__map.ContainsKey(name)) throw new ArgumentException($"Parameter '{name}' مضاف مسبقاً.", nameof(name));
        }

        /// <summary>يتحقق من ان النوع نصي في وضع التصحيح</summary>
        [Conditional("DEBUG")]
        private static void __ValidateStringType(SqlDbType type)
        {
            // رفض اي نوع غير نصي
            if (type is not (SqlDbType.NVarChar or SqlDbType.VarChar or SqlDbType.Char or SqlDbType.NChar or SqlDbType.Text or SqlDbType.NText or SqlDbType.Json))
                throw new ArgumentOutOfRangeException(nameof(type));
        }

        /// <summary>يتحقق من الدقة والمقياس في وضع التصحيح</summary>
        [Conditional("DEBUG")]
        private static void __ValidatePrecisionAndScale(byte precision, byte scale)
        {
            // الدقة بين واحد وثمانية وثلاثين
            if (precision is < 1 or > 38) throw new ArgumentOutOfRangeException(nameof(precision));

            // المقياس لا يتجاوز الدقة
            if (scale > precision) throw new ArgumentOutOfRangeException(nameof(scale));
        }

        /// <summary>يتحقق من الحجم في وضع التصحيح</summary>
        [Conditional("DEBUG")]
        private static void __ValidateSize(int size)
        {
            // اقل قيمة مسموحة هي سالب واحد للحجم المفتوح
            if (size < -1) throw new ArgumentOutOfRangeException(nameof(size));
        }

        /// <summary>يتحقق من مقياس الوقت في وضع التصحيح</summary>
        [Conditional("DEBUG")]
        private static void __ValidateScale(byte scale)
        {
            // مقياس الوقت بين صفر وسبعة
            if (scale > 7) throw new ArgumentOutOfRangeException(nameof(scale), "SQL Server time scale must be between 0 and 7.");
        }

        #endregion

        #region ------------------( الانشاء والتسجيل )------------------

        /// <summary>يضبط خصائص المعامل الاختيارية</summary>
        private static void __ConfigureParameter(SqlParameter parameter, SqlDbType type, int size, byte precision, byte scale, string? typeName, string? udtTypeName)
        {
            // تعيين الحجم اذا حدد
            if (size != 0) parameter.Size = size;

            // تعيين الدقة اذا حددت
            if (precision != 0) parameter.Precision = precision;

            // تعيين المقياس للانواع التي تحتاجه
            if (precision != 0 || type is SqlDbType.Decimal or SqlDbType.Time or SqlDbType.DateTime2 or SqlDbType.DateTimeOffset)
                parameter.Scale = scale;

            // تعيين اسم النوع المعرف
            if (!string.IsNullOrWhiteSpace(typeName)) parameter.TypeName = typeName;

            // تعيين اسم نوع
            // UDT
            if (!string.IsNullOrWhiteSpace(udtTypeName)) parameter.UdtTypeName = udtTypeName;
        }

        /// <summary>يسجل المعامل في القائمة والفهرس</summary>
        private SqlParams __Register(SqlParameter parameter)
        {
            __list.Add(parameter);
            __map[parameter.ParameterName] = parameter;
            return this;
        }

        /// <summary>يضيف معاملا بسيطا بنوع وقيمة والفراغ يتحول الى فراغ قاعدة البيانات</summary>
        private SqlParams __AddSimple(string name, object? value, SqlDbType type)
        {
            var pn = __N(name);
            __CheckDuplicate(pn);
            var parameter = new SqlParameter(pn, type) { Value = value ?? DBNull.Value };
            return __Register(parameter);
        }

        /// <summary>يضيف معاملا بحجم محدد</summary>
        private SqlParams __AddSized(string name, object? value, SqlDbType type, int size)
        {
            var pn = __N(name);
            __CheckDuplicate(pn);
            var parameter = new SqlParameter(pn, type) { Value = value ?? DBNull.Value };

            // تعيين الحجم اذا حدد
            if (size != 0) parameter.Size = size;

            return __Register(parameter);
        }

        /// <summary>يضيف معاملا عشريا بدقة ومقياس</summary>
        private SqlParams __AddDecimalTyped(string name, object? value, byte precision, byte scale)
        {
            var pn = __N(name);
            __CheckDuplicate(pn);
            var parameter = new SqlParameter(pn, SqlDbType.Decimal) { Value = value ?? DBNull.Value, Precision = precision, Scale = scale };
            return __Register(parameter);
        }

        /// <summary>يضيف معاملا زمنيا بمقياس</summary>
        private SqlParams __AddTemporalTyped(string name, object? value, SqlDbType type, byte scale)
        {
            var pn = __N(name);
            __CheckDuplicate(pn);
            var parameter = new SqlParameter(pn, type) { Value = value ?? DBNull.Value, Scale = scale };
            return __Register(parameter);
        }

        /// <summary>يضيف معاملا نصيا</summary>
        private SqlParams __AddTextTyped(string name, string? value, SqlDbType type, int size = 0)
            => __AddSized(name, value, type, size);

        /// <summary>يضيف قيمة تعداد بحسب نوعها الاساسي</summary>
        private SqlParams __AddEnumByUnderlyingType(string name, Enum value)
        {
            var underlying = Enum.GetUnderlyingType(value.GetType());

            // اختيار دالة الاضافة المناسبة للنوع الاساسي
            if (underlying == typeof(byte)) return AddByte(name, Convert.ToByte(value, CultureInfo.InvariantCulture));
            if (underlying == typeof(sbyte)) return AddSByte(name, Convert.ToSByte(value, CultureInfo.InvariantCulture));
            if (underlying == typeof(short)) return AddShort(name, Convert.ToInt16(value, CultureInfo.InvariantCulture));
            if (underlying == typeof(ushort)) return AddUShort(name, Convert.ToUInt16(value, CultureInfo.InvariantCulture));
            if (underlying == typeof(int)) return AddInt(name, Convert.ToInt32(value, CultureInfo.InvariantCulture));
            if (underlying == typeof(uint)) return AddUInt(name, Convert.ToUInt32(value, CultureInfo.InvariantCulture));
            if (underlying == typeof(long)) return AddLong(name, Convert.ToInt64(value, CultureInfo.InvariantCulture));
            if (underlying == typeof(ulong)) return AddULong(name, Convert.ToUInt64(value, CultureInfo.InvariantCulture));

            // الاحتياط عدد صحيح
            return AddInt(name, Convert.ToInt32(value, CultureInfo.InvariantCulture));
        }

        #endregion

        #endregion

        #region =============================( الاضافة الرقمية )=============================

        // جميع دوال هذا القسم تستقبل اسم المعامل ثم القيمة وترجع نفس الكائن
        // النسخ القابلة للفراغ تحول الفراغ الى فراغ قاعدة البيانات

        #region ------------------( الاعداد الصحيحة )------------------

        /// <summary>تضيف معاملا من نوع بايت</summary>
        public SqlParams AddByte(string name, byte value) => __AddSimple(name, value, SqlDbType.TinyInt);

        /// <summary>تضيف معاملا من نوع بايت يقبل الفراغ</summary>
        public SqlParams AddByte(string name, byte? value) => __AddSimple(name, value, SqlDbType.TinyInt);

        /// <summary>تضيف معاملا من نوع بايت بإشارة وتخزنه كعدد صحيح قصير</summary>
        public SqlParams AddSByte(string name, sbyte value) => __AddSimple(name, (short)value, SqlDbType.SmallInt);

        /// <summary>تضيف معاملا من نوع بايت بإشارة يقبل الفراغ</summary>
        public SqlParams AddSByte(string name, sbyte? value) => __AddSimple(name, (short?)value, SqlDbType.SmallInt);

        /// <summary>تضيف معاملا من نوع عدد صحيح قصير</summary>
        public SqlParams AddShort(string name, short value) => __AddSimple(name, value, SqlDbType.SmallInt);

        /// <summary>تضيف معاملا من نوع عدد صحيح قصير يقبل الفراغ</summary>
        public SqlParams AddShort(string name, short? value) => __AddSimple(name, value, SqlDbType.SmallInt);

        /// <summary>تضيف معاملا من نوع عدد صحيح قصير بدون اشارة وتخزنه كعدد صحيح</summary>
        public SqlParams AddUShort(string name, ushort value) => __AddSimple(name, (int)value, SqlDbType.Int);

        /// <summary>تضيف معاملا من نوع عدد صحيح قصير بدون اشارة يقبل الفراغ</summary>
        public SqlParams AddUShort(string name, ushort? value) => __AddSimple(name, (int?)value, SqlDbType.Int);

        /// <summary>تضيف معاملا من نوع عدد صحيح</summary>
        public SqlParams AddInt(string name, int value) => __AddSimple(name, value, SqlDbType.Int);

        /// <summary>تضيف معاملا من نوع عدد صحيح يقبل الفراغ</summary>
        public SqlParams AddInt(string name, int? value) => __AddSimple(name, value, SqlDbType.Int);

        /// <summary>تضيف معاملا من نوع عدد صحيح بدون اشارة وتخزنه كعدد صحيح طويل</summary>
        public SqlParams AddUInt(string name, uint value) => __AddSimple(name, (long)value, SqlDbType.BigInt);

        /// <summary>تضيف معاملا من نوع عدد صحيح بدون اشارة يقبل الفراغ</summary>
        public SqlParams AddUInt(string name, uint? value) => __AddSimple(name, (long?)value, SqlDbType.BigInt);

        /// <summary>تضيف معاملا من نوع عدد صحيح طويل</summary>
        public SqlParams AddLong(string name, long value) => __AddSimple(name, value, SqlDbType.BigInt);

        /// <summary>تضيف معاملا من نوع عدد صحيح طويل يقبل الفراغ</summary>
        public SqlParams AddLong(string name, long? value) => __AddSimple(name, value, SqlDbType.BigInt);

        /// <summary>تضيف معاملا من نوع عدد صحيح طويل بدون اشارة وتخزنه كعدد عشري</summary>
        public SqlParams AddULong(string name, ulong value) => __AddDecimalTyped(name, (decimal)value, 20, 0);

        /// <summary>تضيف معاملا من نوع عدد صحيح طويل بدون اشارة يقبل الفراغ</summary>
        public SqlParams AddULong(string name, ulong? value) => __AddDecimalTyped(name, (decimal?)value, 20, 0);

        /// <summary>تضيف معاملا من نوع عدد صحيح ضخم وتخزنه كعدد عشري بثمانية وثلاثين رقما</summary>
        public SqlParams AddInt128(string name, Int128 value) => __AddDecimalTyped(name, SqlDecimal.Parse(value.ToString(CultureInfo.InvariantCulture)), 38, 0);

        /// <summary>تضيف معاملا من نوع عدد صحيح ضخم يقبل الفراغ</summary>
        public SqlParams AddInt128(string name, Int128? value) => __AddDecimalTyped(name, value.HasValue ? (object)SqlDecimal.Parse(value.Value.ToString(CultureInfo.InvariantCulture)) : null, 38, 0);

        /// <summary>تضيف معاملا من نوع عدد صحيح ضخم بدون اشارة</summary>
        public SqlParams AddUInt128(string name, UInt128 value) => __AddDecimalTyped(name, SqlDecimal.Parse(value.ToString(CultureInfo.InvariantCulture)), 38, 0);

        /// <summary>تضيف معاملا من نوع عدد صحيح ضخم بدون اشارة يقبل الفراغ</summary>
        public SqlParams AddUInt128(string name, UInt128? value) => __AddDecimalTyped(name, value.HasValue ? (object)SqlDecimal.Parse(value.Value.ToString(CultureInfo.InvariantCulture)) : null, 38, 0);

        /// <summary>تضيف معاملا من نوع عدد صحيح بحجم المؤشر</summary>
        public SqlParams AddNativeInt(string name, nint value) => AddLong(name, (long)value);

        /// <summary>تضيف معاملا من نوع عدد صحيح بحجم المؤشر يقبل الفراغ</summary>
        public SqlParams AddNativeInt(string name, nint? value) => value.HasValue ? AddLong(name, (long)value.Value) : AddLong(name, (long?)null);

        /// <summary>تضيف معاملا من نوع عدد صحيح بحجم المؤشر بدون اشارة</summary>
        public SqlParams AddNativeUInt(string name, nuint value) => AddULong(name, (ulong)value);

        /// <summary>تضيف معاملا من نوع عدد صحيح بحجم المؤشر بدون اشارة يقبل الفراغ</summary>
        public SqlParams AddNativeUInt(string name, nuint? value) => value.HasValue ? AddULong(name, (ulong)value.Value) : AddULong(name, (ulong?)null);

        #endregion

        #region ------------------( الاعداد العشرية )------------------

        /// <summary>تضيف معاملا عشريا بنصف الدقة وتخزنه كعدد عشري مفرد</summary>
        public SqlParams AddHalf(string name, Half value) => AddFloat(name, (float)value);

        /// <summary>تضيف معاملا عشريا بنصف الدقة يقبل الفراغ</summary>
        public SqlParams AddHalf(string name, Half? value) => value.HasValue ? AddFloat(name, (float)value.Value) : AddFloat(name, (float?)null);

        /// <summary>تضيف معاملا عشريا مفردا</summary>
        public SqlParams AddFloat(string name, float value) => __AddSimple(name, value, SqlDbType.Real);

        /// <summary>تضيف معاملا عشريا مفردا يقبل الفراغ</summary>
        public SqlParams AddFloat(string name, float? value) => __AddSimple(name, value, SqlDbType.Real);

        /// <summary>تضيف معاملا عشريا مزدوجا</summary>
        public SqlParams AddDouble(string name, double value) => __AddSimple(name, value, SqlDbType.Float);

        /// <summary>تضيف معاملا عشريا مزدوجا يقبل الفراغ</summary>
        public SqlParams AddDouble(string name, double? value) => __AddSimple(name, value, SqlDbType.Float);

        /// <summary>
        /// تضيف معاملا عشريا دقيقا
        /// </summary>
        /// <param name="name">اسم المعامل</param>
        /// <param name="value">القيمة</param>
        /// <param name="precision">الدقة الكلية</param>
        /// <param name="scale">عدد الخانات بعد الفاصلة</param>
        /// <returns>نفس الكائن</returns>
        public SqlParams AddDecimal(string name, decimal value, byte precision = 18, byte scale = 2)
        {
            __ValidatePrecisionAndScale(precision, scale);
            return __AddDecimalTyped(name, value, precision, scale);
        }

        /// <summary>تضيف معاملا عشريا دقيقا يقبل الفراغ</summary>
        public SqlParams AddDecimal(string name, decimal? value, byte precision = 18, byte scale = 2)
        {
            __ValidatePrecisionAndScale(precision, scale);
            return __AddDecimalTyped(name, value, precision, scale);
        }

        /// <summary>تضيف معاملا رقميا دقيقا</summary>
        public SqlParams AddNumeric(string name, decimal value, byte precision = 18, byte scale = 2) => AddDecimal(name, value, precision, scale);

        /// <summary>تضيف معاملا رقميا دقيقا يقبل الفراغ</summary>
        public SqlParams AddNumeric(string name, decimal? value, byte precision = 18, byte scale = 2) => AddDecimal(name, value, precision, scale);

        /// <summary>تضيف معاملا منطقيا</summary>
        public SqlParams AddBoolean(string name, bool value) => __AddSimple(name, value, SqlDbType.Bit);

        /// <summary>تضيف معاملا منطقيا يقبل الفراغ</summary>
        public SqlParams AddBoolean(string name, bool? value) => __AddSimple(name, value, SqlDbType.Bit);

        /// <summary>تضيف معاملا من نوع مبلغ مالي</summary>
        public SqlParams AddMoney(string name, decimal value) => __AddSimple(name, value, SqlDbType.Money);

        /// <summary>تضيف معاملا من نوع مبلغ مالي يقبل الفراغ</summary>
        public SqlParams AddMoney(string name, decimal? value) => __AddSimple(name, value, SqlDbType.Money);

        /// <summary>تضيف معاملا من نوع مبلغ مالي صغير</summary>
        public SqlParams AddSmallMoney(string name, decimal value) => __AddSimple(name, value, SqlDbType.SmallMoney);

        /// <summary>تضيف معاملا من نوع مبلغ مالي صغير يقبل الفراغ</summary>
        public SqlParams AddSmallMoney(string name, decimal? value) => __AddSimple(name, value, SqlDbType.SmallMoney);

        #endregion

        #endregion

        #region =============================( الاضافة النصية )=============================

        // دوال النصوص تقبل الحجم ونوع النص الاختياريين
        // الحجم سالب واحد يعني الحجم الاقصى المفتوح

        /// <summary>تضيف نصا بنوع نص يونيكود متغير</summary>
        public SqlParams AddString(string name, string value) => __AddTextTyped(name, value, SqlDbType.NVarChar);

        /// <summary>تضيف نصا يقبل الفراغ</summary>
        public SqlParams AddNullableString(string name, string? value) => __AddTextTyped(name, value, SqlDbType.NVarChar);

        /// <summary>تضيف نصا بحجم محدد</summary>
        public SqlParams AddString(string name, string value, int size) { __ValidateSize(size); return __AddTextTyped(name, value, SqlDbType.NVarChar, size); }

        /// <summary>تضيف نصا يقبل الفراغ بحجم محدد</summary>
        public SqlParams AddNullableString(string name, string? value, int size) { __ValidateSize(size); return __AddTextTyped(name, value, SqlDbType.NVarChar, size); }

        /// <summary>تضيف نصا بنوع وحجم محددين</summary>
        public SqlParams AddString(string name, string value, SqlDbType type, int size = -1) { __ValidateStringType(type); __ValidateSize(size); return __AddTextTyped(name, value, type, size); }

        /// <summary>تضيف نصا يقبل الفراغ بنوع وحجم محددين</summary>
        public SqlParams AddNullableString(string name, string? value, SqlDbType type, int size = -1) { __ValidateStringType(type); __ValidateSize(size); return __AddTextTyped(name, value, type, size); }

        /// <summary>تضيف نصا يونيكود متغيرا</summary>
        public SqlParams AddNVarChar(string name, string value, int size = -1) => AddString(name, value, SqlDbType.NVarChar, size);

        /// <summary>تضيف نصا يونيكود متغيرا يقبل الفراغ</summary>
        public SqlParams AddNullableNVarChar(string name, string? value, int size = -1) => AddNullableString(name, value, SqlDbType.NVarChar, size);

        /// <summary>تضيف نصا يونيكود ثابت الطول</summary>
        public SqlParams AddNChar(string name, string value, int size = 1) => __AddTextTyped(name, value, SqlDbType.NChar, size);

        /// <summary>تضيف نصا يونيكود ثابت الطول يقبل الفراغ</summary>
        public SqlParams AddNullableNChar(string name, string? value, int size = 1) => __AddTextTyped(name, value, SqlDbType.NChar, size);

        /// <summary>تضيف نصا غير يونيكود متغيرا</summary>
        public SqlParams AddVarChar(string name, string value, int size = -1) => __AddTextTyped(name, value, SqlDbType.VarChar, size);

        /// <summary>تضيف نصا غير يونيكود متغيرا يقبل الفراغ</summary>
        public SqlParams AddNullableVarChar(string name, string? value, int size = -1) => __AddTextTyped(name, value, SqlDbType.VarChar, size);

        /// <summary>تضيف نصا غير يونيكود ثابت الطول</summary>
        public SqlParams AddFixedChar(string name, string value, int size) => __AddTextTyped(name, value, SqlDbType.Char, size);

        /// <summary>تضيف نصا غير يونيكود ثابت الطول يقبل الفراغ</summary>
        public SqlParams AddNullableFixedChar(string name, string? value, int size) => __AddTextTyped(name, value, SqlDbType.Char, size);

        /// <summary>تضيف نصا طويلا قديم النوع</summary>
        public SqlParams AddText(string name, string value, int size = -1) => __AddTextTyped(name, value, SqlDbType.Text, size);

        /// <summary>تضيف نصا طويلا قديم النوع يقبل الفراغ</summary>
        public SqlParams AddNullableText(string name, string? value, int size = -1) => __AddTextTyped(name, value, SqlDbType.Text, size);

        /// <summary>تضيف نصا يونيكود طويلا قديم النوع</summary>
        public SqlParams AddNText(string name, string value, int size = -1) => __AddTextTyped(name, value, SqlDbType.NText, size);

        /// <summary>تضيف نصا يونيكود طويلا قديم النوع يقبل الفراغ</summary>
        public SqlParams AddNullableNText(string name, string? value, int size = -1) => __AddTextTyped(name, value, SqlDbType.NText, size);

        /// <summary>تضيف نص
        /// JSON
        /// </summary>
        public SqlParams AddJson(string name, string json) => __AddTextTyped(name, json, SqlDbType.Json, -1);

        /// <summary>تضيف نص
        /// JSON
        /// يقبل الفراغ
        /// </summary>
        public SqlParams AddNullableJson(string name, string? json) => __AddTextTyped(name, json, SqlDbType.Json, -1);

        /// <summary>تضيف مستند
        /// JSON
        /// بنصه الخام
        /// </summary>
        public SqlParams AddJson(string name, JsonDocument json) => AddJson(name, json.RootElement.GetRawText());

        /// <summary>تضيف عنصر
        /// JSON
        /// بنصه الخام
        /// </summary>
        public SqlParams AddJson(string name, JsonElement json) => AddJson(name, json.GetRawText());

        /// <summary>تضيف حرفا واحدا بنوع يونيكود</summary>
        public SqlParams AddChar(string name, char value) => __AddSized(name, value.ToString(), SqlDbType.NChar, 1);

        /// <summary>تضيف حرفا واحدا يقبل الفراغ</summary>
        public SqlParams AddChar(string name, char? value) => __AddSized(name, value?.ToString(), SqlDbType.NChar, 1);

        /// <summary>تضيف حرفا بحجم محدد</summary>
        public SqlParams AddChar(string name, char value, int size) => __AddSized(name, value.ToString(), SqlDbType.NChar, size);

        /// <summary>تضيف حرفا يقبل الفراغ بحجم محدد</summary>
        public SqlParams AddChar(string name, char? value, int size) => __AddSized(name, value?.ToString(), SqlDbType.NChar, size);

        /// <summary>تضيف حرفا واحدا بنوع غير يونيكود</summary>
        public SqlParams AddAnsiChar(string name, char value) => __AddSized(name, value.ToString(), SqlDbType.Char, 1);

        /// <summary>تضيف حرفا واحدا غير يونيكود يقبل الفراغ</summary>
        public SqlParams AddAnsiChar(string name, char? value) => __AddSized(name, value?.ToString(), SqlDbType.Char, 1);

        #endregion

        #region =============================( التاريخ والوقت )=============================

        // دوال هذا القسم تقبل مقياس الدقة الزمنية من صفر الى سبعة

        /// <summary>تضيف تاريخا ووقتا بدقة عالية</summary>
        public SqlParams AddDateTime(string name, DateTime value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value, SqlDbType.DateTime2, scale); }

        /// <summary>تضيف تاريخا ووقتا بدقة عالية يقبل الفراغ</summary>
        public SqlParams AddDateTime(string name, DateTime? value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value, SqlDbType.DateTime2, scale); }

        /// <summary>تضيف تاريخا ووقتا بالنوع القديم</summary>
        public SqlParams AddSqlDateTime(string name, DateTime value) => __AddSimple(name, value, SqlDbType.DateTime);

        /// <summary>تضيف تاريخا ووقتا بالنوع القديم يقبل الفراغ</summary>
        public SqlParams AddSqlDateTime(string name, DateTime? value) => __AddSimple(name, value, SqlDbType.DateTime);

        /// <summary>تضيف تاريخا ووقتا بدقة الدقيقة</summary>
        public SqlParams AddSmallDateTime(string name, DateTime value) => __AddSimple(name, value, SqlDbType.SmallDateTime);

        /// <summary>تضيف تاريخا ووقتا بدقة الدقيقة يقبل الفراغ</summary>
        public SqlParams AddSmallDateTime(string name, DateTime? value) => __AddSimple(name, value, SqlDbType.SmallDateTime);

        /// <summary>تضيف تاريخا ووقتا مع الازاحة الزمنية</summary>
        public SqlParams AddDateTimeOffset(string name, DateTimeOffset value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value, SqlDbType.DateTimeOffset, scale); }

        /// <summary>تضيف تاريخا ووقتا مع الاحة الزمنية يقبل الفراغ</summary>
        public SqlParams AddDateTimeOffset(string name, DateTimeOffset? value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value, SqlDbType.DateTimeOffset, scale); }

        /// <summary>تضيف مدة زمنية كنوع وقت</summary>
        public SqlParams AddTimeSpan(string name, TimeSpan value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value, SqlDbType.Time, scale); }

        /// <summary>تضيف مدة زمنية يقبل الفراغ</summary>
        public SqlParams AddTimeSpan(string name, TimeSpan? value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value, SqlDbType.Time, scale); }

        /// <summary>تضيف تاريخا فقط</summary>
        public SqlParams AddDateOnly(string name, DateOnly value) => __AddSimple(name, value, SqlDbType.Date);

        /// <summary>تضيف تاريخا فقط يقبل الفراغ</summary>
        public SqlParams AddDateOnly(string name, DateOnly? value) => __AddSimple(name, value, SqlDbType.Date);

        /// <summary>تضيف وقتا فقط</summary>
        public SqlParams AddTimeOnly(string name, TimeOnly value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value.ToTimeSpan(), SqlDbType.Time, scale); }

        /// <summary>تضيف وقتا فقط يقبل الفراغ</summary>
        public SqlParams AddTimeOnly(string name, TimeOnly? value, byte scale = 7) { __ValidateScale(scale); return __AddTemporalTyped(name, value?.ToTimeSpan(), SqlDbType.Time, scale); }

        #endregion

        #region =============================( المعرفات والثنائيات )=============================

        /// <summary>تضيف معرفا فريدا</summary>
        public SqlParams AddGuid(string name, Guid value) => __AddSimple(name, value, SqlDbType.UniqueIdentifier);

        /// <summary>تضيف معرفا فريدا يقبل الفراغ</summary>
        public SqlParams AddGuid(string name, Guid? value) => __AddSimple(name, value, SqlDbType.UniqueIdentifier);

        /// <summary>تضيف بيانات ثنائية متغيرة الطول</summary>
        public SqlParams AddBinary(string name, byte[] value, int size = 0) { __ValidateSize(size); return __AddSized(name, value, SqlDbType.VarBinary, size); }

        /// <summary>تضيف بيانات ثنائية متغيرة الطول تقبل الفراغ</summary>
        public SqlParams AddNullableBinary(string name, byte[]? value, int size = 0) { __ValidateSize(size); return __AddSized(name, value, SqlDbType.VarBinary, size); }

        /// <summary>تضيف ذاكرة ثنائية قابلة للتعديل</summary>
        public SqlParams AddMemoryBinary(string name, Memory<byte> value, int size = 0) { __ValidateSize(size); return __AddSized(name, value.ToArray(), SqlDbType.VarBinary, size); }

        /// <summary>تضيف ذاكرة ثنائية قابلة للتعديل تقبل الفراغ</summary>
        public SqlParams AddNullableMemoryBinary(string name, Memory<byte>? value, int size = 0) { __ValidateSize(size); return __AddSized(name, value?.ToArray(), SqlDbType.VarBinary, size); }

        /// <summary>تضيف ذاكرة ثنائية للقراءة فقط</summary>
        public SqlParams AddReadOnlyMemoryBinary(string name, ReadOnlyMemory<byte> value, int size = 0) { __ValidateSize(size); return __AddSized(name, value.ToArray(), SqlDbType.VarBinary, size); }

        /// <summary>تضيف ذاكرة ثنائية للقراءة فقط تقبل الفراغ</summary>
        public SqlParams AddNullableReadOnlyMemoryBinary(string name, ReadOnlyMemory<byte>? value, int size = 0) { __ValidateSize(size); return __AddSized(name, value?.ToArray(), SqlDbType.VarBinary, size); }

        /// <summary>تضيف بيانات ثنائية ثابتة الطول</summary>
        public SqlParams AddFixedBinary(string name, byte[] value, int size) => __AddSized(name, value, SqlDbType.Binary, size);

        /// <summary>تضيف بيانات ثنائية ثابتة الطول تقبل الفراغ</summary>
        public SqlParams AddNullableFixedBinary(string name, byte[]? value, int size) => __AddSized(name, value, SqlDbType.Binary, size);

        /// <summary>تضيف صورة بالنوع القديم</summary>
        public SqlParams AddImage(string name, byte[] value, int size = -1) => __AddSized(name, value, SqlDbType.Image, size);

        /// <summary>تضيف صورة بالنوع القديم تقبل الفراغ</summary>
        public SqlParams AddNullableImage(string name, byte[]? value, int size = -1) => __AddSized(name, value, SqlDbType.Image, size);

        /// <summary>تضيف ختما زمنيا</summary>
        public SqlParams AddTimestamp(string name, byte[] value) => __AddSized(name, value, SqlDbType.Timestamp, 8);

        /// <summary>تضيف ختما زمنيا يقبل الفراغ</summary>
        public SqlParams AddNullableTimestamp(string name, byte[]? value) => __AddSized(name, value, SqlDbType.Timestamp, 8);

        /// <summary>تضيف نسخة الصف</summary>
        public SqlParams AddRowVersion(string name, byte[] value) => AddTimestamp(name, value);

        /// <summary>تضيف نسخة الصف تقبل الفراغ</summary>
        public SqlParams AddNullableRowVersion(string name, byte[]? value) => AddNullableTimestamp(name, value);

        #endregion

        #region =============================( الانواع المعقدة )=============================

        #region ------------------( اكس ام ال والمتغير )------------------

        /// <summary>تضيف نص
        /// XML
        /// </summary>
        public SqlParams AddXml(string name, string xml) => __AddSimple(name, xml, SqlDbType.Xml);

        /// <summary>تضيف نص
        /// XML
        /// يقبل الفراغ
        /// </summary>
        public SqlParams AddNullableXml(string name, string? xml) => __AddSimple(name, xml, SqlDbType.Xml);

        /// <summary>تضيف قارئ
        /// XML
        /// </summary>
        public SqlParams AddXml(string name, XmlReader reader) => __AddSimple(name, reader, SqlDbType.Xml);

        /// <summary>تضيف قيمة
        /// SqlXml
        /// </summary>
        public SqlParams AddXml(string name, SqlXml xml) => __AddSimple(name, xml, SqlDbType.Xml);

        /// <summary>تضيف قيمة
        /// SqlXml
        /// تقبل الفراغ
        /// </summary>
        public SqlParams AddNullableSqlXml(string name, SqlXml? xml) => __AddSimple(name, xml != null && !xml.IsNull ? xml.Value : null, SqlDbType.Xml);

        /// <summary>تضيف قيمة من نوع متغير</summary>
        public SqlParams AddVariant(string name, object value)
        {
#if DEBUG
            // التحقق من ان القيمة غير فارغة
            ArgumentNullException.ThrowIfNull(value);
#endif
            return __AddSimple(name, value, SqlDbType.Variant);
        }

        /// <summary>تضيف قيمة من نوع متغير تقبل الفراغ</summary>
        public SqlParams AddNullableVariant(string name, object? value) => __AddSimple(name, value, SqlDbType.Variant);

        #endregion

        #region ------------------( الانواع المعرفة من المستخدم )------------------

        /// <summary>
        /// تضيف نوعا معرفا من المستخدم
        /// </summary>
        /// <param name="name">اسم المعامل</param>
        /// <param name="value">القيمة</param>
        /// <param name="udtTypeName">اسم النوع في قاعدة البيانات</param>
        /// <returns>نفس الكائن</returns>
        public SqlParams AddUdt(string name, object value, string udtTypeName)
        {
#if DEBUG
            // التحقق من القيمة واسم النوع
            ArgumentNullException.ThrowIfNull(value);
            ArgumentException.ThrowIfNullOrWhiteSpace(udtTypeName);
#endif
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, SqlDbType.Udt) { Value = value, UdtTypeName = udtTypeName };
            return __Register(p);
        }

        /// <summary>تضيف نوعا معرفا من المستخدم يقبل الفراغ</summary>
        public SqlParams AddNullableUdt(string name, object? value, string udtTypeName)
        {
#if DEBUG
            // التحقق من اسم النوع
            ArgumentException.ThrowIfNullOrWhiteSpace(udtTypeName);
#endif
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, SqlDbType.Udt) { Value = value ?? DBNull.Value, UdtTypeName = udtTypeName };
            return __Register(p);
        }

        /// <summary>تضيف نوعا جغرافيا</summary>
        public SqlParams AddGeography(string name, object g) => AddUdt(name, g, "geography");

        /// <summary>تضيف نوعا جغرافيا يقبل الفراغ</summary>
        public SqlParams AddNullableGeography(string name, object? g) => AddNullableUdt(name, g, "geography");

        /// <summary>تضيف نوعا هندسيا</summary>
        public SqlParams AddGeometry(string name, object g) => AddUdt(name, g, "geometry");

        /// <summary>تضيف نوعا هندسيا يقبل الفراغ</summary>
        public SqlParams AddNullableGeometry(string name, object? g) => AddNullableUdt(name, g, "geometry");

        /// <summary>تضيف نوع التسلسل الهرمي</summary>
        public SqlParams AddHierarchyId(string name, object h) => AddUdt(name, h, "hierarchyid");

        /// <summary>تضيف نوع التسلسل الهرمي يقبل الفراغ</summary>
        public SqlParams AddNullableHierarchyId(string name, object? h) => AddNullableUdt(name, h, "hierarchyid");

        #endregion

        #region ------------------( المتجهات والجداول )------------------

        /// <summary>تضيف متجها</summary>
        public SqlParams AddVector(string name, object v)
        {
#if DEBUG
            // التحقق من ان القيمة غير فارغة
            ArgumentNullException.ThrowIfNull(v);
#endif
            return __AddSimple(name, v, SqlDbType.Vector);
        }

        /// <summary>تضيف متجها يقبل الفراغ</summary>
        public SqlParams AddNullableVector(string name, object? v) => __AddSimple(name, v, SqlDbType.Vector);

        /// <summary>
        /// تضيف معاملا من نوع جدول بجدول بيانات
        /// </summary>
        /// <param name="name">اسم المعامل</param>
        /// <param name="table">جدول البيانات</param>
        /// <param name="typeName">اسم نوع الجدول في قاعدة البيانات</param>
        /// <returns>نفس الكائن</returns>
        public SqlParams AddTable(string name, DataTable table, string typeName)
        {
#if DEBUG
            // التحقق من الجدول واسم النوع
            ArgumentNullException.ThrowIfNull(table);
            ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
#endif
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, SqlDbType.Structured) { Value = table, TypeName = typeName };
            return __Register(p);
        }

        /// <summary>تضيف معاملا من نوع جدول بقارئ بيانات</summary>
        public SqlParams AddTable(string name, DbDataReader reader, string typeName)
        {
#if DEBUG
            // التحقق من القارئ واسم النوع
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
#endif
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, SqlDbType.Structured) { Value = reader, TypeName = typeName };
            return __Register(p);
        }

        /// <summary>تضيف معاملا من نوع جدول بسجلات بيانات</summary>
        public SqlParams AddTable(string name, IEnumerable<SqlDataRecord> records, string typeName)
        {
#if DEBUG
            // التحقق من السجلات واسم النوع
            ArgumentNullException.ThrowIfNull(records);
            ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
#endif
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, SqlDbType.Structured) { Value = records, TypeName = typeName };
            return __Register(p);
        }

        #endregion

        #endregion

        #region =============================( المخرجات والقيمة المرجعة )=============================

        /// <summary>
        /// تضيف معامل مخرجات
        /// </summary>
        /// <param name="name">اسم المعامل</param>
        /// <param name="type">نوع المعامل</param>
        /// <param name="size">الحجم</param>
        /// <param name="precision">الدقة</param>
        /// <param name="scale">المقياس</param>
        /// <param name="typeName">اسم نوع الجدول</param>
        /// <param name="udtTypeName">اسم النوع المعرف</param>
        /// <returns>نفس الكائن</returns>
        public SqlParams AddOutput(string name, SqlDbType type, int size = 0, byte precision = 0, byte scale = 0, string? typeName = null, string? udtTypeName = null)
        {
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, type) { Direction = ParameterDirection.Output };
            __ConfigureParameter(p, type, size, precision, scale, typeName, udtTypeName);
            return __Register(p);
        }

        /// <summary>تضيف معاملا للادخال والاخراج معا</summary>
        public SqlParams AddInputOutput(string name, SqlDbType type, object? value, int size = 0, byte precision = 0, byte scale = 0, string? typeName = null, string? udtTypeName = null)
        {
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, type) { Direction = ParameterDirection.InputOutput, Value = value ?? DBNull.Value };
            __ConfigureParameter(p, type, size, precision, scale, typeName, udtTypeName);
            return __Register(p);
        }

        /// <summary>تضيف معامل القيمة المرجعة باسم افتراضي</summary>
        public SqlParams AddReturn()
        {
            const string pn = "@ReturnValue";
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, SqlDbType.Int) { Direction = ParameterDirection.ReturnValue };
            return __Register(p);
        }

        /// <summary>تضيف معامل القيمة المرجعة باسم محدد</summary>
        public SqlParams AddReturn(string name)
        {
            var pn = __N(name);
            __CheckDuplicate(pn);
            var p = new SqlParameter(pn, SqlDbType.Int) { Direction = ParameterDirection.ReturnValue };
            return __Register(p);
        }

        #endregion

        #region =============================( الاضافة العامة )=============================

        #region ------------------( الاضافة بحسب نوع القيمة وقت التشغيل )------------------

        /// <summary>
        /// تضيف معاملا وتختار نوعه من نوع القيمة وقت التشغيل
        /// </summary>
        /// <param name="name">اسم المعامل</param>
        /// <param name="value">القيمة</param>
        /// <returns>نفس الكائن</returns>
        public SqlParams Add(string name, object? value)
        {
            // الفراغ يضاف كقيمة فارغة
            if (value is null or DBNull) return AddNullableVariant(name, null);

            // اختيار دالة الاضافة بحسب نوع القيمة
            return value switch
            {
                byte v => AddByte(name, v),
                sbyte v => AddSByte(name, v),
                short v => AddShort(name, v),
                ushort v => AddUShort(name, v),
                int v => AddInt(name, v),
                uint v => AddUInt(name, v),
                long v => AddLong(name, v),
                ulong v => AddULong(name, v),
                Int128 v => AddInt128(name, v),
                UInt128 v => AddUInt128(name, v),
                nint v => AddNativeInt(name, v),
                nuint v => AddNativeUInt(name, v),
                Half v => AddHalf(name, v),
                float v => AddFloat(name, v),
                double v => AddDouble(name, v),
                decimal v => AddDecimal(name, v),
                bool v => AddBoolean(name, v),
                char v => AddChar(name, v),
                string v => AddString(name, v),
                DateTime v => AddDateTime(name, v),
                DateTimeOffset v => AddDateTimeOffset(name, v),
                TimeSpan v => AddTimeSpan(name, v),
                DateOnly v => AddDateOnly(name, v),
                TimeOnly v => AddTimeOnly(name, v),
                Guid v => AddGuid(name, v),
                byte[] v => AddBinary(name, v),
                JsonDocument v => AddJson(name, v),
                JsonElement v => AddJson(name, v),
                SqlXml v => v.IsNull ? AddNullableSqlXml(name, null) : AddXml(name, v),
                SqlDateTime v => v.IsNull ? AddSqlDateTime(name, (DateTime?)null) : AddSqlDateTime(name, v.Value),
                SqlGuid v => v.IsNull ? AddGuid(name, (Guid?)null) : AddGuid(name, v.Value),
                SqlChars v => v.IsNull ? AddNullableString(name, null) : AddString(name, new string(v.Value)),
                SqlBinary v => v.IsNull ? AddNullableBinary(name, null) : AddBinary(name, v.Value),
                SqlBytes v => v.IsNull ? AddNullableBinary(name, null) : AddBinary(name, v.Value),
                SqlString v => v.IsNull ? AddNullableString(name, null) : AddString(name, v.Value),
                SqlBoolean v => v.IsNull ? AddBoolean(name, (bool?)null) : AddBoolean(name, v.Value),
                SqlByte v => v.IsNull ? AddByte(name, (byte?)null) : AddByte(name, v.Value),
                SqlInt16 v => v.IsNull ? AddShort(name, (short?)null) : AddShort(name, v.Value),
                SqlInt32 v => v.IsNull ? AddInt(name, (int?)null) : AddInt(name, v.Value),
                SqlInt64 v => v.IsNull ? AddLong(name, (long?)null) : AddLong(name, v.Value),
                SqlSingle v => v.IsNull ? AddFloat(name, (float?)null) : AddFloat(name, v.Value),
                SqlDouble v => v.IsNull ? AddDouble(name, (double?)null) : AddDouble(name, v.Value),
                SqlDecimal v => v.IsNull ? AddDecimal(name, (decimal?)null) : AddDecimal(name, v.Value),
                SqlMoney v => v.IsNull ? AddMoney(name, (decimal?)null) : AddMoney(name, v.Value),
                Enum v => __AddEnumByUnderlyingType(name, v),
                _ => AddVariant(name, value)
            };
        }

        #endregion

        //#region ------------------( نسخ الاضافة المحددة النوع )------------------

        //// النسخ التالية تحول الاستدعاء الى دالة الاضافة المناسبة بدون فحص نوع وقت التشغيل

        ///// <summary>تضيف بايت</summary>
        //public SqlParams Add(string name, byte value) => AddByte(name, value);

        ///// <summary>تضيف بايت يقبل الفراغ</summary>
        //public SqlParams Add(string name, byte? value) => AddByte(name, value);

        ///// <summary>تضيف بايت بإشارة</summary>
        //public SqlParams Add(string name, sbyte value) => AddSByte(name, value);

        ///// <summary>تضيف بايت بإشارة يقبل الفراغ</summary>
        //public SqlParams Add(string name, sbyte? value) => AddSByte(name, value);

        ///// <summary>تضيف عددا صحيحا قصيرا</summary>
        //public SqlParams Add(string name, short value) => AddShort(name, value);

        ///// <summary>تضيف عددا صحيحا قصيرا يقبل الفراغ</summary>
        //public SqlParams Add(string name, short? value) => AddShort(name, value);

        ///// <summary>تضيف عددا صحيحا قصيرا بدون اشارة</summary>
        //public SqlParams Add(string name, ushort value) => AddUShort(name, value);

        ///// <summary>تضيف عددا صحيحا قصيرا بدون اشارة يقبل الفراغ</summary>
        //public SqlParams Add(string name, ushort? value) => AddUShort(name, value);

        ///// <summary>تضيف عددا صحيحا</summary>
        //public SqlParams Add(string name, int value) => AddInt(name, value);

        ///// <summary>تضيف عددا صحيحا يقبل الفراغ</summary>
        //public SqlParams Add(string name, int? value) => AddInt(name, value);

        ///// <summary>تضيف عددا صحيحا بدون اشارة</summary>
        //public SqlParams Add(string name, uint value) => AddUInt(name, value);

        ///// <summary>تضيف عددا صحيحا بدون اشارة يقبل الفراغ</summary>
        //public SqlParams Add(string name, uint? value) => AddUInt(name, value);

        ///// <summary>تضيف عددا صحيحا طويلا</summary>
        //public SqlParams Add(string name, long value) => AddLong(name, value);

        ///// <summary>تضيف عددا صحيحا طويلا يقبل الفراغ</summary>
        //public SqlParams Add(string name, long? value) => AddLong(name, value);

        ///// <summary>تضيف عددا صحيحا طويلا بدون اشارة</summary>
        //public SqlParams Add(string name, ulong value) => AddULong(name, value);

        ///// <summary>تضيف عددا صحيحا طويلا بدون اشارة يقبل الفراغ</summary>
        //public SqlParams Add(string name, ulong? value) => AddULong(name, value);

        ///// <summary>تضيف عددا صحيحا ضخما</summary>
        //public SqlParams Add(string name, Int128 value) => AddInt128(name, value);

        ///// <summary>تضيف عددا صحيحا ضخما يقبل الفراغ</summary>
        //public SqlParams Add(string name, Int128? value) => AddInt128(name, value);

        ///// <summary>تضيف عددا صحيحا ضخما بدون اشارة</summary>
        //public SqlParams Add(string name, UInt128 value) => AddUInt128(name, value);

        ///// <summary>تضيف عددا صحيحا ضخما بدون اشارة يقبل الفراغ</summary>
        //public SqlParams Add(string name, UInt128? value) => AddUInt128(name, value);

        ///// <summary>تضيف عددا عشريا مفردا</summary>
        //public SqlParams Add(string name, float value) => AddFloat(name, value);

        ///// <summary>تضيف عددا عشريا مفردا يقبل الفراغ</summary>
        //public SqlParams Add(string name, float? value) => AddFloat(name, value);

        ///// <summary>تضيف عددا عشريا مزدوجا</summary>
        //public SqlParams Add(string name, double value) => AddDouble(name, value);

        ///// <summary>تضيف عددا عشريا مزدوجا يقبل الفراغ</summary>
        //public SqlParams Add(string name, double? value) => AddDouble(name, value);

        ///// <summary>تضيف عددا عشريا دقيقا</summary>
        //public SqlParams Add(string name, decimal value, byte precision = 18, byte scale = 2) => AddDecimal(name, value, precision, scale);

        ///// <summary>تضيف عددا عشريا دقيقا يقبل الفراغ</summary>
        //public SqlParams Add(string name, decimal? value, byte precision = 18, byte scale = 2) => AddDecimal(name, value, precision, scale);

        ///// <summary>تضيف قيمة منطقية</summary>
        //public SqlParams Add(string name, bool value) => AddBoolean(name, value);

        ///// <summary>تضيف قيمة منطقية تقبل الفراغ</summary>
        //public SqlParams Add(string name, bool? value) => AddBoolean(name, value);

        ///// <summary>تضيف نصا</summary>
        //public SqlParams Add(string name, string value) => AddString(name, value);

        ///// <summary>تضيف نصا يقبل الفراغ</summary>
        //public SqlParams AddNullable(string name, string? value) => AddNullableString(name, value);

        ///// <summary>تضيف نصا بحجم محدد</summary>
        //public SqlParams Add(string name, string value, int size) => AddString(name, value, size);

        ///// <summary>تضيف نصا يقبل الفراغ بحجم محدد</summary>
        //public SqlParams AddNullable(string name, string? value, int size) => AddNullableString(name, value, size);

        ///// <summary>تضيف حرفا</summary>
        //public SqlParams Add(string name, char value) => AddChar(name, value);

        ///// <summary>تضيف حرفا يقبل الفراغ</summary>
        //public SqlParams Add(string name, char? value) => AddChar(name, value);

        ///// <summary>تضيف تاريخا ووقتا</summary>
        //public SqlParams Add(string name, DateTime value) => AddDateTime(name, value);

        ///// <summary>تضيف تاريخا ووقتا يقبل الفراغ</summary>
        //public SqlParams Add(string name, DateTime? value) => AddDateTime(name, value);

        ///// <summary>تضيف تاريخا ووقتا مع الاحة الزمنية</summary>
        //public SqlParams Add(string name, DateTimeOffset value) => AddDateTimeOffset(name, value);

        ///// <summary>تضيف تاريخا ووقتا مع الاحة الزمنية يقبل الفراغ</summary>
        //public SqlParams Add(string name, DateTimeOffset? value) => AddDateTimeOffset(name, value);

        ///// <summary>تضيف مدة زمنية</summary>
        //public SqlParams Add(string name, TimeSpan value) => AddTimeSpan(name, value);

        ///// <summary>تضيف مدة زمنية تقبل الفراغ</summary>
        //public SqlParams Add(string name, TimeSpan? value) => AddTimeSpan(name, value);

        ///// <summary>تضيف تاريخا فقط</summary>
        //public SqlParams Add(string name, DateOnly value) => AddDateOnly(name, value);

        ///// <summary>تضيف تاريخا فقط يقبل الفراغ</summary>
        //public SqlParams Add(string name, DateOnly? value) => AddDateOnly(name, value);

        ///// <summary>تضيف وقتا فقط</summary>
        //public SqlParams Add(string name, TimeOnly value) => AddTimeOnly(name, value);

        ///// <summary>تضيف وقتا فقط يقبل الفراغ</summary>
        //public SqlParams Add(string name, TimeOnly? value) => AddTimeOnly(name, value);

        ///// <summary>تضيف معرفا فريدا</summary>
        //public SqlParams Add(string name, Guid value) => AddGuid(name, value);

        ///// <summary>تضيف معرفا فريدا يقبل الفراغ</summary>
        //public SqlParams Add(string name, Guid? value) => AddGuid(name, value);

        ///// <summary>تضيف بيانات ثنائية</summary>
        //public SqlParams Add(string name, byte[] value) => AddBinary(name, value);

        ///// <summary>تضيف بيانات ثنائية تقبل الفراغ</summary>
        //public SqlParams AddNullable(string name, byte[]? value) => AddNullableBinary(name, value);

        //#endregion

        #region ------------------( الاضافة من القواميس والكائنات )------------------

        /// <summary>
        /// تضيف كل عناصر قاموس كمعاملات
        /// </summary>
        /// <param name="dictionary">القاموس بالاسم والقيمة</param>
        /// <returns>نفس الكائن</returns>
        public SqlParams AddDictionary(IDictionary<string, object?> dictionary)
        {
            // التحقق من ان القاموس غير فارغ المرجع
            ArgumentNullException.ThrowIfNull(dictionary);

            // اضافة كل عنصر
            foreach (var pair in dictionary) Add(pair.Key, pair.Value);

            return this;
        }

        /// <summary>
        /// تضيف خصائص كائن كمعاملات بنفس اسماء الخصائص
        /// </summary>
        /// <param name="value">الكائن</param>
        /// <param name="ignoreNull">تجاهل الخصائص الفارغة</param>
        /// <returns>نفس الكائن</returns>
        public SqlParams AddObject(object value, bool ignoreNull = false)
        {
            // التحقق من ان الكائن غير فارغ
            ArgumentNullException.ThrowIfNull(value);

            var properties = value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (var property in properties)
            {
                // تجاهل الخصائص غير القابلة للقراءة والمفهرسات
                if (!property.CanRead || property.GetIndexParameters().Length != 0) continue;

                var propertyValue = property.GetValue(value);

                // تجاهل القيمة الفارغة عند الطلب
                if (ignoreNull && propertyValue is null) continue;

                Add(property.Name, propertyValue);
            }

            return this;
        }

        #endregion

        #endregion

        #region =============================( الاستعلام والادارة )=============================

        #region ------------------( البحث )------------------

        /// <summary>يتحقق من وجود معامل بالاسم</summary>
        public bool Contains(string name) => __map.ContainsKey(__N(name));

        /// <summary>
        /// يحاول الحصول على معامل بالاسم
        /// </summary>
        /// <param name="name">اسم المعامل</param>
        /// <param name="parameter">المعامل اذا وجد</param>
        /// <returns>صحيح اذا وجد</returns>
        public bool TryGetParameter(string name, out SqlParameter? parameter)
        {
            // محاولة البحث في الفهرس
            if (__map.TryGetValue(__N(name), out var found)) { parameter = found; return true; }

            parameter = null;
            return false;
        }

        #endregion

        #region ------------------( قراءة القيم )------------------

        /// <summary>
        /// يقرأ قيمة معامل محولة الى النوع المطلوب
        /// </summary>
        /// <param name="name">اسم المعامل</param>
        /// <returns>القيمة او القيمة الافتراضية اذا لم يوجد او كان فارغا</returns>
        public T? Get<T>(string name)
        {
            // المعامل غير موجود
            if (!__map.TryGetValue(__N(name), out var parameter)) return default;

            var value = parameter.Value;

            // القيمة فارغة
            if (value is null or DBNull) return default;

            // القيمة من النوع المطلوب مباشرة
            if (value is T typed) return typed;

            var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

            // حالة التعداد
            if (targetType.IsEnum) return (T)Enum.ToObject(targetType, value);

            return (T)Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
        }

        /// <summary>يقرأ اول قيمة مخرجات غير فارغة بنوع قيمي</summary>
        public T? GetFirstOutput<T>() where T : struct
        {
            foreach (var parameter in __list)
                // اول معامل ليس ادخالا وله قيمة
                if (parameter.Direction != ParameterDirection.Input && parameter.Value is not (null or DBNull))
                    return (T)Convert.ChangeType(parameter.Value, typeof(T), CultureInfo.InvariantCulture);

            return null;
        }

        /// <summary>يقرأ اول قيمة مخرجات غير فارغة كتعداد</summary>
        public T? GetFirstEnumOutput<T>() where T : struct, Enum
        {
            foreach (var parameter in __list)
                // اول معامل ليس ادخالا وله قيمة
                if (parameter.Direction != ParameterDirection.Input && parameter.Value is not (null or DBNull))
                    return (T)Enum.ToObject(typeof(T), parameter.Value);

            return null;
        }

        /// <summary>يقرأ اول قيمة مخرجات نصية</summary>
        public string? GetFirstStringOutput()
        {
            foreach (var parameter in __list)
                // اول معامل ليس ادخالا وقيمته نص
                if (parameter.Direction != ParameterDirection.Input && parameter.Value is string value) return value;

            return null;
        }

        /// <summary>يقرأ القيمة الخام لمعامل او فارغ</summary>
        public object? GetValue(string name)
        {
            // المعامل غير موجود
            if (!__map.TryGetValue(__N(name), out var parameter)) return null;

            return parameter.Value is DBNull ? null : parameter.Value;
        }

        #endregion

        #region ------------------( الحذف والتحويل )------------------

        /// <summary>يحذف معاملا بالاسم</summary>
        public bool Remove(string name)
        {
            var pn = __N(name);

            // المعامل غير موجود
            if (!__map.Remove(pn, out var parameter)) return false;

            __list.Remove(parameter);
            return true;
        }

        /// <summary>يمسح كل المعاملات</summary>
        public void Clear() { __list.Clear(); __map.Clear(); }

        /// <summary>يعيد المعاملات كمصفوفة</summary>
        public SqlParameter[] ToArray() => __list.ToArray();

        /// <summary>يعيد معدد المعاملات</summary>
        public IEnumerator<SqlParameter> GetEnumerator() => __list.GetEnumerator();

        /// <summary>يعيد المعدد غير العام</summary>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion

        #endregion
    }

    #endregion
}

namespace DBHelper
{
    #region =============================( فئات التهيئة والتسجيل )=============================

    public sealed class sAppSettingsStore : IAppSettingsStore
    {
        private readonly string __path;
        private readonly object __lock = new();
        private static readonly JsonSerializerOptions __writeOpts = new() { WriteIndented = true };

        public sAppSettingsStore(string? path = null) => __path = path ?? Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");

        public string? GetConnectionString(string name)
        {
            lock (__lock)
            {
                if (!File.Exists(__path)) return null;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(__path));
                    return doc.RootElement.TryGetProperty("ConnectionStrings", out var conns) && conns.TryGetProperty(name, out var v) ? v.GetString() : null;
                }
                catch { return null; }
            }
        }

        public void EnsureDefault(string name, string defaultValue)
        {
            lock (__lock)
            {
                JsonObject root;
                if (File.Exists(__path)) { try { root = JsonNode.Parse(File.ReadAllText(__path)) as JsonObject ?? new JsonObject(); } catch { root = new JsonObject(); } }
                else root = new JsonObject();
                if (root["ConnectionStrings"] is not JsonObject conns) { conns = new JsonObject(); root["ConnectionStrings"] = conns; }
                if (!conns.ContainsKey(name))
                {
                    conns[name] = JsonValue.Create(defaultValue);
                    var dir = Path.GetDirectoryName(__path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(__path, root.ToJsonString(__writeOpts));
                }
            }
        }
    }

    public sealed class sStaticConnectionStringProvider : IConnectionStringProvider
    {
        private readonly string __cs;
        public sStaticConnectionStringProvider(string connectionString)
            => __cs = string.IsNullOrWhiteSpace(connectionString) ? throw new ArgumentException("Connection string فارغة.", nameof(connectionString)) : connectionString;
        public string GetConnectionString() => __cs;
    }

    public sealed class sAppSettingsConnectionStringProvider : IConnectionStringProvider
    {
        private readonly IAppSettingsStore __store;
        private readonly string __name;
        private readonly string __default;
        public sAppSettingsConnectionStringProvider(IAppSettingsStore store, string name = "SqlServer", string? defaultValue = null)
        { __store = store; __name = name; __default = defaultValue ?? string.Empty; }
        public string GetConnectionString()
        {
            var cs = __store.GetConnectionString(__name);
            if (string.IsNullOrWhiteSpace(cs)) { __store.EnsureDefault(__name, __default); cs = __store.GetConnectionString(__name); }
            return string.IsNullOrWhiteSpace(cs) ? throw new InvalidOperationException($"Connection string '{__name}' غير مهيأة.") : cs;
        }
    }

    public sealed class sConsoleLogSink : ILogSink
    {
        private readonly enLogLevel __min;
        public sConsoleLogSink(enLogLevel minLevel = enLogLevel.Warning) => __min = minLevel;
        public ValueTask WriteAsync(recLogEntry entry, CancellationToken ct = default)
        {
            if (entry.Level < __min) return default;
            Console.WriteLine($"[{entry.Timestamp:HH:mm:ss}] [{entry.Level}] {entry.Title}: {entry.Message}");
            return default;
        }
    }

    public sealed class sFileLogSink : ILogSink, IAsyncDisposable
    {
        private readonly Channel<recLogEntry> __channel;
        private readonly Task __worker;
        private readonly string __dir;
        private readonly enLogLevel __min;
        private readonly CancellationTokenSource __cts;

        public sFileLogSink(string dir, enLogLevel minLevel = enLogLevel.Warning, int capacity = 10_000)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be at least 1.");
            __dir = dir; __min = minLevel;
            Directory.CreateDirectory(dir);
            __channel = Channel.CreateBounded<recLogEntry>(new BoundedChannelOptions(capacity)
            { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true, SingleWriter = false });
            __cts = new CancellationTokenSource();
            __worker = Task.Run(__ProcessLoopAsync);
        }

        public ValueTask WriteAsync(recLogEntry entry, CancellationToken ct = default)
        {
            if (entry.Level < __min) return default;
            __channel.Writer.TryWrite(entry);
            return default;
        }

        private async Task __ProcessLoopAsync()
        {
            var buffer = new List<recLogEntry>(128);
            var reader = __channel.Reader;
            try
            {
                while (await reader.WaitToReadAsync(__cts.Token).ConfigureAwait(false))
                {
                    buffer.Clear();
                    while (buffer.Count < 128 && reader.TryRead(out var e)) buffer.Add(e);
                    if (buffer.Count > 0) await __FlushAsync(buffer).ConfigureAwait(false);
                    if (buffer.Count == 128) await Task.Delay(150, __cts.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
        }

        private async Task __FlushAsync(List<recLogEntry> entries)
        {
            try
            {
                foreach (var g in entries.GroupBy(e => e.Timestamp.ToString("yyyy-MM-dd")))
                {
                    var path = Path.Combine(__dir, $"log_{g.Key}.log");
                    var sb = new StringBuilder(g.Count() * 128);
                    foreach (var e in g)
                    {
                        sb.Append(e.Timestamp.ToString("HH:mm:ss.fff"))
                          .Append(" | ").Append(e.Level)
                          .Append(" | ").Append(e.Category)
                          .Append(" | ").Append(e.Title)
                          .Append(" | ").Append(e.Message);
                        if (e.Exception != null)
                            sb.Append(" | EX: ").Append(e.Exception.GetType().Name).Append(": ").Append(e.Exception.Message);
                        sb.AppendLine();
                    }
                    await File.AppendAllTextAsync(path, sb.ToString(), __cts.Token).ConfigureAwait(false);
                }
            }
            catch { }
        }

        public async ValueTask DisposeAsync()
        {
            __channel.Writer.TryComplete();
            __cts.Cancel();
            try { await __worker.ConfigureAwait(false); } catch { }
            __cts.Dispose();
        }
    }

    public sealed class sCompositeLogger : IErrorLogger
    {
        private readonly ILogSink[] __sinks;
        public sCompositeLogger(IEnumerable<ILogSink> sinks) => __sinks = sinks.ToArray();
        public sCompositeLogger(params ILogSink[] sinks) => __sinks = (ILogSink[])sinks.Clone();

        public void Log(string category, string title, string message, Exception? ex = null, enLogLevel level = enLogLevel.Error)
        {
            var entry = new recLogEntry(DateTimeOffset.UtcNow, level, category, title, message, ex);
            foreach (var s in __sinks) { try { _ = s.WriteAsync(entry); } catch { } }
        }

        public void LogTransient(string operation, int attempt, int delayMs, Exception ex)
            => Log("Transient", operation, $"attempt {attempt}, retry in {delayMs}ms: {ex.Message}", ex, enLogLevel.Warning);
    }

    public sealed class clsSqlExecutorOptions
    {
        public int CommandTimeoutSeconds { get; set; } = 30;
        public bool RethrowInDebug { get; set; } = true;
    }

    public sealed class sDefaultRetryPolicy : IRetryPolicy
    {
        private static readonly HashSet<int> __transient =
        [-2, 1205, 4060, 10928, 10929, 40197, 40501, 40613, 233, 64, 18401, 18456, 20, 17197, 11001, 10053, 10054, 10060];
        private readonly IErrorLogger __logger;
        public sDefaultRetryPolicy(IErrorLogger logger) => __logger = logger;

        public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, string operationName,
            byte maxAttempts = 5, ushort baseDelayMs = 500, CancellationToken ct = default)
        {
            Exception? last = null;
            for (byte attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try { return await operation(ct).ConfigureAwait(false); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (SqlException ex) when (IsTransient(ex))
                {
                    last = ex;
                    int delay = __BackoffWithJitter(baseDelayMs, attempt);
                    __logger.LogTransient(operationName, attempt, delay, ex);
                    if (attempt < maxAttempts) await Task.Delay(delay, ct).ConfigureAwait(false);
                }
            }
            throw new InvalidOperationException($"Operation '{operationName}' failed after {maxAttempts} attempts.", last);
        }

        public static bool IsTransient(SqlException ex)
        {
            if (ex.Errors is null || ex.Errors.Count == 0) return false;
            foreach (SqlError err in ex.Errors) if (__transient.Contains(err.Number)) return true;
            return false;
        }

        private static int __BackoffWithJitter(int baseMs, int attempt)
        {
            double capped = Math.Min(baseMs * Math.Pow(2, attempt - 1), 10_000);
            double jitter = capped * (Random.Shared.NextDouble() * 0.6 - 0.3);
            return (int)Math.Max(50, capped + jitter);
        }
    }

    public sealed class sNoRetryPolicy : IRetryPolicy
    {
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> op, string name,
            byte maxAttempts = 5, ushort baseDelayMs = 500, CancellationToken ct = default) => op(ct);
    }

    internal sealed class sSqlQueryBuilder : ISqlQueryBuilder
    {
        private readonly ConcurrentDictionary<string, string> __cache = new(StringComparer.Ordinal);
        public string Sanitize(string name) => __cache.GetOrAdd(name, static n => $"[{n.Replace("]", "]]")}]");

        public string BuildInsert(string tableName, IReadOnlyList<string> columns, int rowCount)
        {
            if (rowCount == 0 || columns.Count == 0) return string.Empty;
            var sb = new StringBuilder(64 + rowCount * columns.Count * 8);
            sb.Append("INSERT INTO ").Append(Sanitize(tableName)).Append(" (");
            for (int i = 0; i < columns.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(Sanitize(columns[i])); }
            sb.Append(") VALUES ");
            for (int r = 0; r < rowCount; r++)
            {
                if (r > 0) sb.Append(", ");
                sb.Append('(');
                for (int c = 0; c < columns.Count; c++) { if (c > 0) sb.Append(", "); sb.Append('@').Append(columns[c]).Append(r); }
                sb.Append(')');
            }
            return sb.ToString();
        }

        public string BuildUpdate(string tableName, IReadOnlyList<string> setColumns, string whereColumn, int idCount)
        {
            var sb = new StringBuilder(64 + setColumns.Count * 16 + idCount * 8);
            sb.Append("UPDATE ").Append(Sanitize(tableName)).Append(" SET ");
            for (int i = 0; i < setColumns.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(Sanitize(setColumns[i])).Append(" = @").Append(setColumns[i]); }
            sb.Append(" WHERE ").Append(Sanitize(whereColumn)).Append(" IN (");
            for (int i = 0; i < idCount; i++) { if (i > 0) sb.Append(','); sb.Append("@id").Append(i); }
            sb.Append(')');
            return sb.ToString();
        }

        public string BuildDeleteByIds(string tableName, string columnName, int idCount)
        {
            var sb = new StringBuilder(64 + idCount * 8);
            sb.Append("DELETE FROM ").Append(Sanitize(tableName)).Append(" WHERE ").Append(Sanitize(columnName)).Append(" IN (");
            for (int i = 0; i < idCount; i++) { if (i > 0) sb.Append(','); sb.Append("@id").Append(i); }
            sb.Append(')');
            return sb.ToString();
        }
    }

    public static class clsDataTableConverter
    {
        public static DataTable Convert(IReadOnlyList<Dictionary<string, object>> records)
        {
            ArgumentNullException.ThrowIfNull(records);
            var dt = new DataTable();
            if (records.Count == 0) return dt;
            var first = records[0];
            foreach (var kv in first) dt.Columns.Add(kv.Key, kv.Value?.GetType() ?? typeof(object));
            var cols = dt.Columns.Cast<DataColumn>().ToArray();
            foreach (var rec in records)
            {
                var row = dt.NewRow();
                for (int i = 0; i < cols.Length; i++)
                {
                    var col = cols[i];
                    row[col] = rec.TryGetValue(col.ColumnName, out var v) && v is not null ? v : DBNull.Value;
                }
                dt.Rows.Add(row);
            }
            return dt;
        }

        public static DataTable ConvertIds(string columnName, IEnumerable<int> ids)
        {
            ArgumentNullException.ThrowIfNull(columnName);
            ArgumentNullException.ThrowIfNull(ids);
            var dt = new DataTable();
            dt.Columns.Add(columnName, typeof(int));
            foreach (var id in ids) dt.Rows.Add(id);
            return dt;
        }
    }

    public static class clsDataReaderExtensions
    {
        public static byte GetByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<byte>(i); }
        public static byte? GetNullableByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<byte>(i); }
        public static sbyte GetSByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<sbyte>(i); }
        public static sbyte? GetNullableSByte(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<sbyte>(i); }
        public static short GetShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<short>(i); }
        public static short? GetNullableShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<short>(i); }
        public static ushort GetUShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<ushort>(i); }
        public static ushort? GetNullableUShort(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<ushort>(i); }
        public static int GetInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<int>(i); }
        public static int? GetNullableInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<int>(i); }
        public static uint GetUInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<uint>(i); }
        public static uint? GetNullableUInt(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<uint>(i); }
        public static long GetLong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<long>(i); }
        public static long? GetNullableLong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<long>(i); }
        public static ulong GetULong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<ulong>(i); }
        public static ulong? GetNullableULong(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<ulong>(i); }
        public static float GetFloat(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<float>(i); }
        public static float? GetNullableFloat(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<float>(i); }
        public static double GetDouble(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<double>(i); }
        public static double? GetNullableDouble(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<double>(i); }
        public static decimal GetDecimal(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<decimal>(i); }
        public static decimal? GetNullableDecimal(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<decimal>(i); }
        public static bool GetBoolean(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<bool>(i); }
        public static bool? GetNullableBoolean(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<bool>(i); }
        public static char GetChar(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<char>(i); }
        public static char? GetNullableChar(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<char>(i); }
        public static string? GetString(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<string>(i); }
        public static string GetNotNullString(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? string.Empty : r.GetFieldValue<string>(i); }
        public static DateTime GetDateTime(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<DateTime>(i); }
        public static DateTime? GetNullableDateTime(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<DateTime>(i); }
        public static DateTimeOffset GetDateTimeOffset(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<DateTimeOffset>(i); }
        public static DateTimeOffset? GetNullableDateTimeOffset(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<DateTimeOffset>(i); }
        public static TimeSpan GetTimeSpan(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<TimeSpan>(i); }
        public static TimeSpan? GetNullableTimeSpan(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<TimeSpan>(i); }
        public static Guid GetGuid(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<Guid>(i); }
        public static Guid? GetNullableGuid(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<Guid>(i); }
        public static byte[]? GetBinary(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<byte[]>(i); }
        public static byte[] GetNotNullBinary(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? Array.Empty<byte>() : r.GetFieldValue<byte[]>(i); }

        public static TEnum GetEnum<TEnum>(this SqlDataReader r, string name) where TEnum : struct, Enum
        { var i = r.GetOrdinal(name); if (r.IsDBNull(i)) return default; return __ConvertEnum<TEnum>(r.GetValue(i)); }

        public static TEnum? GetNullableEnum<TEnum>(this SqlDataReader r, string name) where TEnum : struct, Enum
        { var i = r.GetOrdinal(name); if (r.IsDBNull(i)) return null; return __ConvertEnum<TEnum>(r.GetValue(i)); }

        private static TEnum __ConvertEnum<TEnum>(object value) where TEnum : struct, Enum
        {
            if (value is TEnum enumValue) return enumValue;
            if (value is string text)
            {
                if (Enum.TryParse(text, true, out TEnum parsed)) return parsed;
                if (long.TryParse(text, out var number)) return (TEnum)Enum.ToObject(typeof(TEnum), number);
                throw new FormatException($"Cannot convert value '{text}' to enum {typeof(TEnum).Name}.");
            }
            return (TEnum)Enum.ToObject(typeof(TEnum), value);
        }

#if NET6_0_OR_GREATER
        public static DateOnly GetDateOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<DateOnly>(i); }
        public static DateOnly? GetNullableDateOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<DateOnly>(i); }
        public static TimeOnly GetTimeOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? default : r.GetFieldValue<TimeOnly>(i); }
        public static TimeOnly? GetNullableTimeOnly(this SqlDataReader r, string name) { var i = r.GetOrdinal(name); return r.IsDBNull(i) ? null : r.GetFieldValue<TimeOnly>(i); }
#endif

        public static T? Get<T>(this SqlDataReader r, string name)
        {
            var i = r.GetOrdinal(name);
            return r.IsDBNull(i) ? default : r.GetFieldValue<T>(i);
        }
    }

    #endregion

    #region =============================( sSqlExecutor )=============================

    internal sealed class sSqlExecutor(
        IConnectionStringProvider cs,
        IRetryPolicy retry,
        IErrorLogger logger,
        clsSqlExecutorOptions? opts = null) : ISqlExecutor
    {
        private readonly clsSqlExecutorOptions __opts = opts ?? new clsSqlExecutorOptions();

        public Task<(bool ok, T? data)> ExecuteScalarAsync<T>(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var value = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    return await cmd.ExecuteScalarAsync(token).ConfigureAwait(false);
                }, nameof(ExecuteScalarAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, __ConvertScalar<T>(value));
            }, ct);

        public Task<(bool ok, int? rows)> ExecuteNonQueryAsync(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var rows = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    return await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                }, nameof(ExecuteNonQueryAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, rows == -1 ? (int?)null : rows);
            }, ct);

        public Task<(bool ok, T? data)> ExecuteSingleAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default, SqlCredential? sqlCredential = null) where T : class
            => __SafeAsync(async c =>
            {
                var obj = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow, token).ConfigureAwait(false);
                    return await reader.ReadAsync(token).ConfigureAwait(false) ? mapper(reader) : null;
                }, nameof(ExecuteSingleAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, obj);
            }, ct);

        public Task<(bool ok, List<T>? data)> ExecuteReaderAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default, SqlCredential? sqlCredential = null) where T : class
            => __SafeAsync(async c =>
            {
                var list = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    return await __ReadSetAsync(reader, mapper, token).ConfigureAwait(false);
                }, nameof(ExecuteReaderAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<T>?)list);
            }, ct);

        public async Task<(bool ok, List<T>? data)> ExecuteColumnAsync<T>(dtoSqlRequest req, string columnName, CancellationToken ct = default, SqlCredential? sqlCredential = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
            var (ok, data) = await __SafeAsync<List<T>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    int ordinal = -1;
                    var values = new List<T>();
                    while (await reader.ReadAsync(token).ConfigureAwait(false))
                    {
                        if (ordinal < 0) ordinal = reader.GetOrdinal(columnName);
                        if (reader.IsDBNull(ordinal)) { values.Add(default!); continue; }
                        values.Add(__ConvertScalarRequired<T>(reader.GetValue(ordinal)));
                    }
                    return values;
                }, nameof(ExecuteColumnAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<T>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, Dictionary<TKey, TValue>? data)> ExecuteDictionaryAsync<TKey, TValue>(
            dtoSqlRequest req, Func<SqlDataReader, TKey> keyMapper, Func<SqlDataReader, TValue> valueMapper,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where TKey : notnull where TValue : class
        {
            ArgumentNullException.ThrowIfNull(keyMapper);
            ArgumentNullException.ThrowIfNull(valueMapper);
            var (ok, data) = await __SafeAsync<Dictionary<TKey, TValue>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var dict = new Dictionary<TKey, TValue>();
                    while (await reader.ReadAsync(token).ConfigureAwait(false)) dict[keyMapper(reader)] = valueMapper(reader);
                    return dict;
                }, nameof(ExecuteDictionaryAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (Dictionary<TKey, TValue>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public Task<(bool ok, DataTable? data)> ExecuteDataTableAsync(dtoSqlRequest req, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var dt = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    return await __FillAsync(reader, "Table", token).ConfigureAwait(false);
                }, nameof(ExecuteDataTableAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (DataTable?)dt);
            }, ct);

        public Task<(bool ok, Dictionary<string, DataTable>? data)> ExecuteTablesByNameAsync(dtoSqlRequest req, IReadOnlyList<string> tableNames, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            => __SafeAsync(async c =>
            {
                var dict = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var result = new Dictionary<string, DataTable>();
                    int idx = 0;
                    do
                    {
                        var name = idx < tableNames.Count ? tableNames[idx] : $"Table{idx}";
                        idx++;
                        result[name] = await __FillAsync(reader, name, token).ConfigureAwait(false);
                    } while (await reader.NextResultAsync(token).ConfigureAwait(false));
                    return result;
                }, nameof(ExecuteTablesByNameAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (Dictionary<string, DataTable>?)dict);
            }, ct);

        public Task<(bool ok, bool? success)> ExecuteTransactionAsync(IReadOnlyList<dtoSqlRequest> commands, CancellationToken ct = default, SqlCredential? sqlCredential = null)
        {
            if (commands.Count == 0) return Task.FromResult<(bool, bool?)>((true, true));
            var first = commands[0];
            var maxAttempts = first.RetryAttempts;
            var retryDelayMs = first.RetryDelayMs;

            return __SafeAsync(async c =>
            {
                var ok = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(token).ConfigureAwait(false);
                    await using (var xa = new SqlCommand("SET XACT_ABORT ON;", conn, tx))
                        await xa.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                    try
                    {
                        foreach (var r in commands)
                        {
                            await using var cmd = __Prepare(conn, r, tx);
                            await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                        }
                        await tx.CommitAsync(token).ConfigureAwait(false);
                        return true;
                    }
                    catch
                    {
                        try { await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
                        throw;
                    }
                }, nameof(ExecuteTransactionAsync), maxAttempts, retryDelayMs, c).ConfigureAwait(false);
                return (true, (bool?)ok);
            }, ct);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b)> ExecuteResultsAsync<T1, T2>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    return (a, b);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c)> ExecuteResultsAsync<T1, T2, T3>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?, List<T3>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    List<T3>? c3 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m3, token).ConfigureAwait(false) : [];
                    return (a, b, c3);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2, data.Item3);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d)> ExecuteResultsAsync<T1, T2, T3, T4>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class where T4 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?, List<T3>?, List<T4>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    List<T3>? c3 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m3, token).ConfigureAwait(false) : [];
                    List<T4>? d = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m4, token).ConfigureAwait(false) : [];
                    return (a, b, c3, d);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2, data.Item3, data.Item4);
        }

        public async Task<(bool ok, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d, List<T5>? e)> ExecuteResultsAsync<T1, T2, T3, T4, T5>(dtoSqlRequest req,
            Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4, Func<SqlDataReader, T5> m5,
            CancellationToken ct = default, SqlCredential? sqlCredential = null)
            where T1 : class where T2 : class where T3 : class where T4 : class where T5 : class
        {
            var (ok, data) = await __SafeAsync<(List<T1>?, List<T2>?, List<T3>?, List<T4>?, List<T5>?)>(async c =>
            {
                var res = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    List<T1>? a = await __ReadSetAsync(r, m1, token).ConfigureAwait(false);
                    List<T2>? b = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m2, token).ConfigureAwait(false) : [];
                    List<T3>? c3 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m3, token).ConfigureAwait(false) : [];
                    List<T4>? d = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m4, token).ConfigureAwait(false) : [];
                    List<T5>? e5 = await r.NextResultAsync(token).ConfigureAwait(false) ? await __ReadSetAsync(r, m5, token).ConfigureAwait(false) : [];
                    return (a, b, c3, d, e5);
                }, nameof(ExecuteResultsAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, res);
            }, ct).ConfigureAwait(false);
            return (ok, data.Item1, data.Item2, data.Item3, data.Item4, data.Item5);
        }

        // ============ Tree overloads (1/2/3/4/5 children) ============

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild> childMapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(childMapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(childForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild>()
                ?? throw new InvalidOperationException(
                    $"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild).Name}. " +
                    $"أضف خاصية ICollection<{typeof(TChild).Name}> في {typeof(TParent).Name} وأعد البناء.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, childMapper, childForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            CancellationToken ct = default,
            SqlCredential? sqlCredential = null)
            where TParent : class where TChild1 : class where TChild2 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>()
                ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>()
                ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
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
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(child3Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child3ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");
            var a3 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild3>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild3).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child3Mapper, child3ForeignKeySelector, a3, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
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
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(child3Mapper);
            ArgumentNullException.ThrowIfNull(child4Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child3ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child4ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");
            var a3 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild3>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild3).Name}.");
            var a4 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild4>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild4).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child3Mapper, child3ForeignKeySelector, a3, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child4Mapper, child4ForeignKeySelector, a4, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        public async Task<(bool ok, List<TParent>? data)> ExecuteParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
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
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
        {
            ArgumentNullException.ThrowIfNull(parentMapper);
            ArgumentNullException.ThrowIfNull(child1Mapper);
            ArgumentNullException.ThrowIfNull(child2Mapper);
            ArgumentNullException.ThrowIfNull(child3Mapper);
            ArgumentNullException.ThrowIfNull(child4Mapper);
            ArgumentNullException.ThrowIfNull(child5Mapper);
            ArgumentNullException.ThrowIfNull(parentKeySelector);
            ArgumentNullException.ThrowIfNull(child1ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child2ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child3ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child4ForeignKeySelector);
            ArgumentNullException.ThrowIfNull(child5ForeignKeySelector);

            var a1 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild1>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild1).Name}.");
            var a2 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild2>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild2).Name}.");
            var a3 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild3>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild3).Name}.");
            var a4 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild4>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild4).Name}.");
            var a5 = DBHelper.Runtime.__ParentChildRegistryCache.Get<TParent, TChild5>() ?? throw new InvalidOperationException($"لم يُسجَّل ربط {typeof(TParent).Name} → {typeof(TChild5).Name}.");

            var (ok, data) = await __SafeAsync<List<TParent>?>(async c =>
            {
                var result = await retry.ExecuteAsync(async token =>
                {
                    await using var conn = new SqlConnection(cs.GetConnectionString(), sqlCredential);
                    await using var cmd = __Prepare(conn, req);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    await using var reader = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false);
                    var parents = await __ReadSetAsync(reader, parentMapper, token).ConfigureAwait(false);
                    var parentsByKey = new Dictionary<object, TParent>(parents.Count);
                    foreach (var p in parents) { var pk = parentKeySelector(p); if (pk is not null) parentsByKey[pk] = p; }
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child1Mapper, child1ForeignKeySelector, a1, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child2Mapper, child2ForeignKeySelector, a2, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child3Mapper, child3ForeignKeySelector, a3, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child4Mapper, child4ForeignKeySelector, a4, parentsByKey, token).ConfigureAwait(false);
                    if (await reader.NextResultAsync(token).ConfigureAwait(false))
                        await __AttachChildrenAsync(reader, child5Mapper, child5ForeignKeySelector, a5, parentsByKey, token).ConfigureAwait(false);
                    return parents;
                }, nameof(ExecuteParentChildTreeAsync), req.RetryAttempts, req.RetryDelayMs, c).ConfigureAwait(false);
                return (true, (List<TParent>?)result);
            }, ct).ConfigureAwait(false);
            return (ok, data);
        }

        // ============ Helpers ============

        private static async Task __AttachChildrenAsync<TParent, TChild>(
            SqlDataReader reader, Func<SqlDataReader, TChild> childMapper, Func<TChild, object?> fkSelector,
            Action<TParent, TChild> attachAction, Dictionary<object, TParent> parentsByKey, CancellationToken token)
            where TParent : class where TChild : class
        {
            var children = await __ReadSetAsync(reader, childMapper, token).ConfigureAwait(false);
            foreach (var child in children)
            {
                var fk = fkSelector(child);
                if (fk is null) continue;
                if (parentsByKey.TryGetValue(fk, out var parent)) attachAction(parent, child);
            }
        }

        private SqlCommand __Prepare(SqlConnection conn, dtoSqlRequest req, SqlTransaction? tx = null)
        {
            var cmd = new SqlCommand(req.Query, conn) { CommandType = req.Type, CommandTimeout = __opts.CommandTimeoutSeconds, Transaction = tx };
            if (req.Parameters is { Count: > 0 }) cmd.Parameters.AddRange(req.Parameters.ToArray());
            return cmd;
        }

        private static async Task<List<T>> __ReadSetAsync<T>(SqlDataReader r, Func<SqlDataReader, T> mapper, CancellationToken ct) where T : class
        {
            var list = new List<T>();
            while (await r.ReadAsync(ct).ConfigureAwait(false)) { var o = mapper(r); if (o != null) list.Add(o); }
            return list;
        }

        private static async Task<DataTable> __FillAsync(SqlDataReader reader, string name, CancellationToken ct)
        {
            var dt = new DataTable(name);
            for (int i = 0; i < reader.FieldCount; i++) dt.Columns.Add(reader.GetName(i), reader.GetFieldType(i));
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var row = dt.NewRow();
                for (int i = 0; i < reader.FieldCount; i++) row[i] = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
                dt.Rows.Add(row);
            }
            return dt;
        }

        private async Task<(bool, T)> __SafeAsync<T>(Func<CancellationToken, Task<(bool ok, T data)>> op, CancellationToken ct)
        {
            try { return await op(ct).ConfigureAwait(false); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                logger.Log("SqlExecutor", "ExecutionFailed", ex.Message, ex);
                if (__opts.RethrowInDebug) throw;
                return (false, default!);
            }
        }

        private static T? __ConvertScalar<T>(object? value)
        {
            if (value is null || value is DBNull) return default;
            if (value is T t) return t;
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            if (target == typeof(Guid)) return (T)(object)Guid.Parse(value.ToString()!);
            if (target.IsEnum) return (T)Enum.ToObject(target, value);
#if NET6_0_OR_GREATER
            if (target == typeof(DateOnly)) return (T)(object)DateOnly.FromDateTime(Convert.ToDateTime(value));
            if (target == typeof(TimeOnly))
                return value is TimeSpan ts ? (T)(object)TimeOnly.FromTimeSpan(ts) : (T)(object)TimeOnly.FromDateTime(Convert.ToDateTime(value));
#endif
            return (T)Convert.ChangeType(value, target);
        }

        private static T __ConvertScalarRequired<T>(object? value)
        {
            if (value is null || value is DBNull) return default!;
            if (value is T t) return t;
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            if (target == typeof(Guid)) return (T)(object)Guid.Parse(value.ToString()!);
            if (target.IsEnum) return (T)Enum.ToObject(target, value);
#if NET6_0_OR_GREATER
            if (target == typeof(DateOnly)) return (T)(object)DateOnly.FromDateTime(Convert.ToDateTime(value));
            if (target == typeof(TimeOnly))
                return value is TimeSpan ts ? (T)(object)TimeOnly.FromTimeSpan(ts) : (T)(object)TimeOnly.FromDateTime(Convert.ToDateTime(value));
#endif
            return (T)Convert.ChangeType(value, target);
        }
    }

    #endregion

    #region =============================( خدمة sCRUD الكائنية )=============================

    /// <summary>خدمة CRUD — مع/بدون مابرز</summary>
    public sealed class sCRUD
    {
        private readonly ISqlExecutor __db;
        private readonly ISqlQueryBuilder __sql;

        public sCRUD(ISqlExecutor db, ISqlQueryBuilder sql)
        {
            __db = db;
            __sql = sql;
        }

        #region ------------------( الإضافة )------------------

        public async Task<(bool success, int? data)> AddAsync(dtoSqlRequest req, CancellationToken ct = default)
        {
            var (ok, value) = await __db.ExecuteScalarAsync<object>(req, ct).ConfigureAwait(false);
            if (!ok) return (false, null);
            if (value is null or DBNull) return (true, null);
            return (true, Convert.ToInt32(value));
        }

        #endregion

        #region ------------------( القيمة القياسية )------------------

        public Task<(bool success, T? data)> GetScalarValueAsync<T>(dtoSqlRequest req, CancellationToken ct = default)
            => __db.ExecuteScalarAsync<T>(req, ct);

        #endregion

        #region ------------------( عمود واحد )------------------

        public Task<(bool success, List<T>? data)> GetColumnValuesAsync<T>(dtoSqlRequest req, string columnName, CancellationToken ct = default)
            => __db.ExecuteColumnAsync<T>(req, columnName, ct);

        #endregion

        #region ------------------( قراءة عنصر واحد )------------------

        /// <summary>مع مابر</summary>
        public Task<(bool success, T? data)> GetAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default)
            where T : class
            => __db.ExecuteSingleAsync(req, mapper, ct);

        /// <summary>بدون مابر — يستخدم [GenerateMappersFor]</summary>
        public Task<(bool success, T? data)> GetAsync<T>(dtoSqlRequest req, CancellationToken ct = default)
            where T : class
        {
            var mapper = Runtime.__MapperRegistry.GetRequired<T>();
            return __db.ExecuteSingleAsync(req, mapper, ct);
        }

        public Task<(bool success, T? data)> GetByColumnValueAsync<T>(
            string query, Func<SqlDataReader, T> mapper, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
            where T : class
            => GetAsync(new dtoSqlRequest(query, new SqlParams().Add(columnName, columnValue), type), mapper, ct);

        public Task<(bool success, T? data)> GetByColumnValueAsync<T>(
            string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
            where T : class
            => GetAsync<T>(new dtoSqlRequest(query, new SqlParams().Add(columnName, columnValue), type), ct);

        #endregion

        #region ------------------( قاموس )------------------

        public Task<(bool success, Dictionary<TKey, TValue>? data)> GetDictionaryAsync<TKey, TValue>(
            dtoSqlRequest req, Func<SqlDataReader, TKey> keyMapper, Func<SqlDataReader, TValue> valueMapper,
            CancellationToken ct = default)
            where TKey : notnull where TValue : class
            => __db.ExecuteDictionaryAsync(req, keyMapper, valueMapper, ct);

        #endregion

        #region ------------------( القوائم والجداول )------------------

        /// <summary>مع مابر</summary>
        public Task<(bool success, List<T>? data)> GetAllAsync<T>(dtoSqlRequest req, Func<SqlDataReader, T> mapper, CancellationToken ct = default)
            where T : class
            => __db.ExecuteReaderAsync(req, mapper, ct);

        /// <summary>بدون مابر</summary>
        public Task<(bool success, List<T>? data)> GetAllAsync<T>(dtoSqlRequest req, CancellationToken ct = default)
            where T : class
        {
            var mapper = Runtime.__MapperRegistry.GetRequired<T>();
            return __db.ExecuteReaderAsync(req, mapper, ct);
        }

        public Task<(bool success, DataTable? data)> GetDataTableAsync(dtoSqlRequest req, CancellationToken ct = default)
            => __db.ExecuteDataTableAsync(req, ct);

        public Task<(bool success, Dictionary<string, DataTable>? data)> GetTablesAsync(dtoSqlRequest req, IReadOnlyList<string> tableNames, CancellationToken ct = default)
            => __db.ExecuteTablesByNameAsync(req, tableNames, ct);

        #endregion

        #region ------------------( التحديث والحذف )------------------

        public async Task<(bool success, bool? data)> UpdateAsync(dtoSqlRequest req, CancellationToken ct = default)
        {
            var (ok, rows) = await __db.ExecuteNonQueryAsync(req, ct).ConfigureAwait(false);
            if (!ok) return (false, null);
            return (true, rows is not null ? rows > 0 : null);
        }

        public Task<(bool success, bool? data)> DeleteAsync(dtoSqlRequest req, CancellationToken ct = default) => UpdateAsync(req, ct);

        public Task<(bool success, bool? data)> DeleteAsync(
            string query, string columnName, object columnValue,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
        {
            var p = new SqlParams().Add(columnName, columnValue);
            if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
            return DeleteAsync(new dtoSqlRequest(query, p, type), ct);
        }

        #endregion

        #region ------------------( الوجود )------------------

        public async Task<(bool success, bool? data)> IsExistAsync(dtoSqlRequest req, CancellationToken ct = default)
        {
            var (ok, value) = await __db.ExecuteScalarAsync<bool>(req, ct).ConfigureAwait(false);
            return ok ? (true, value) : (false, null);
        }

        public Task<(bool success, bool? data)> IsExistAsync(string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
            => IsExistAsync(new dtoSqlRequest(query, new SqlParams().Add(columnName, columnValue), type), ct);

        #endregion

        #region ------------------( المعاملة )------------------

        public Task<(bool success, bool? data)> ExecuteBatchOperationsAsync(IReadOnlyList<dtoSqlRequest> commands, CancellationToken ct = default)
            => __db.ExecuteTransactionAsync(commands, ct);

        #endregion

        #region ------------------( الإضافة الدفعية )------------------

        public async Task<(bool success, bool? data)> AddRecordsAsync(
            string query, string tableName, IReadOnlyList<Dictionary<string, object>> records,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(records);
            if (records.Count == 0) return (true, false);
            (bool success, int? rows) res;

            if (type == CommandType.StoredProcedure)
            {
                var p = new SqlParams();
                p.AddTable("@Records", clsDataTableConverter.Convert(records), $"{tableName}TableType");
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(query, p, type), ct).ConfigureAwait(false);
            }
            else
            {
                var cols = records[0].Keys.ToList();
                bool applyUserCol = userId.HasValue && !string.IsNullOrEmpty(userColumnName);
                if (applyUserCol && !cols.Contains(userColumnName!)) cols.Add(userColumnName!);

                var sqlText = __sql.BuildInsert(tableName, cols, records.Count);
                var p = new SqlParams((uint)(records.Count * cols.Count));
                for (int i = 0; i < records.Count; i++)
                {
                    foreach (var c in cols)
                    {
                        object v;
                        if (applyUserCol && c == userColumnName) v = userId!.Value;
                        else if (records[i].TryGetValue(c, out var rv)) v = rv ?? DBNull.Value;
                        else v = DBNull.Value;
                        p.Add($"{c}{i}", v);
                    }
                }
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(sqlText, p, type), ct).ConfigureAwait(false);
            }
            return res.success ? (true, res.rows > 0) : (false, null);
        }

        #endregion

        #region ------------------( التحديث الدفعي )------------------

        public async Task<(bool success, bool? data)> UpdateRecordsAsync(
            string query, string tableName, string columnName, IReadOnlyList<int> ids,
            Dictionary<string, object> updateValues,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            ArgumentNullException.ThrowIfNull(updateValues);
            if (ids.Count == 0) return (true, false);
            (bool success, int? rows) res;

            if (type == CommandType.StoredProcedure)
            {
                var p = new SqlParams();
                p.AddTable("@Ids", clsDataTableConverter.ConvertIds(columnName, ids), $"{columnName}TableType");
                p.AddTable("@Records", clsDataTableConverter.Convert([updateValues]), $"{tableName}TableType");
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(query, p, type), ct).ConfigureAwait(false);
            }
            else
            {
                var valuesCopy = new Dictionary<string, object>(updateValues);
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName))
                    valuesCopy[userColumnName] = userId.Value;

                var sqlText = __sql.BuildUpdate(tableName, valuesCopy.Keys.ToList(), columnName, ids.Count);
                var p = new SqlParams((uint)(valuesCopy.Count + ids.Count));
                foreach (var kv in valuesCopy) p.Add(kv.Key, kv.Value);
                for (int i = 0; i < ids.Count; i++) p.Add($"id{i}", ids[i]);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(sqlText, p, type), ct).ConfigureAwait(false);
            }
            return res.success ? (true, res.rows > 0) : (false, null);
        }

        #endregion

        #region ------------------( الحذف الدفعي )------------------

        public async Task<(bool success, bool? data)> DeleteRecordsByIdsAsync(
            string query, string tableName, string columnName, IReadOnlyList<int> ids,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.Text, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(ids);
            if (ids.Count == 0) return (true, false);
            (bool success, int? rows) res;

            if (type == CommandType.StoredProcedure)
            {
                var p = new SqlParams();
                p.AddTable("@Ids", clsDataTableConverter.ConvertIds(columnName, ids), $"{columnName}TableType");
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName)) p.Add(userColumnName, userId.Value);
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(query, p, type), ct).ConfigureAwait(false);
            }
            else
            {
                var sqlText = __sql.BuildDeleteByIds(tableName, columnName, ids.Count);
                var p = new SqlParams((uint)(ids.Count + 1));
                for (int i = 0; i < ids.Count; i++) p.Add($"id{i}", ids[i]);
                if (userId.HasValue && !string.IsNullOrEmpty(userColumnName))
                {
                    sqlText += $" AND {__sql.Sanitize(userColumnName!)} = @userColumnValue";
                    p.Add("userColumnValue", userId.Value);
                }
                res = await __db.ExecuteNonQueryAsync(new dtoSqlRequest(sqlText, p, type), ct).ConfigureAwait(false);
            }
            return res.success ? (true, res.rows > 0) : (false, null);
        }

        #endregion

        #region ------------------( النتائج المتعددة )------------------

        public Task<(bool success, List<T1>? a, List<T2>? b)>
            GetListsAsync<T1, T2>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, CancellationToken ct = default)
                where T1 : class where T2 : class
            => __db.ExecuteResultsAsync(req, m1, m2, ct);

        public Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c)>
            GetListsAsync<T1, T2, T3>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3, CancellationToken ct = default)
                where T1 : class where T2 : class where T3 : class
            => __db.ExecuteResultsAsync(req, m1, m2, m3, ct);

        public Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d)>
            GetListsAsync<T1, T2, T3, T4>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4, CancellationToken ct = default)
                where T1 : class where T2 : class where T3 : class where T4 : class
            => __db.ExecuteResultsAsync(req, m1, m2, m3, m4, ct);

        public Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d, List<T5>? e)>
            GetListsAsync<T1, T2, T3, T4, T5>(dtoSqlRequest req,
                Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4,
                Func<SqlDataReader, T5> m5, CancellationToken ct = default)
                where T1 : class where T2 : class where T3 : class where T4 : class where T5 : class
            => __db.ExecuteResultsAsync(req, m1, m2, m3, m4, m5, ct);

        #endregion

        #region ------------------( شجرة الأب والأبناء )------------------

        /// <summary>مع مابرز</summary>
        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild> childMapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, childMapper,
                parentKeySelector, childForeignKeySelector, ct);

        /// <summary>بدون مابرز — يستخدم [GenerateMappersFor]</summary>
        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var cm = Runtime.__MapperRegistry.GetRequired<TChild>();
            return __db.ExecuteParentChildTreeAsync(req, pm, cm, parentKeySelector, childForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 2 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 3 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            dtoSqlRequest req,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper, child3Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 4 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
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
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 5 أبناء - مع مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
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
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
            => __db.ExecuteParentChildTreeAsync(req, parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper, child5Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 2 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 3 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            var m3 = Runtime.__MapperRegistry.GetRequired<TChild3>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2, m3,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 4 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            var m3 = Runtime.__MapperRegistry.GetRequired<TChild3>();
            var m4 = Runtime.__MapperRegistry.GetRequired<TChild4>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2, m3, m4,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);
        }

        #endregion

        #region ------------------( شجرة: 5 أبناء - بدون مابرز )------------------

        public Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            dtoSqlRequest req,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            Func<TChild5, object?> child5ForeignKeySelector,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
        {
            var pm = Runtime.__MapperRegistry.GetRequired<TParent>();
            var m1 = Runtime.__MapperRegistry.GetRequired<TChild1>();
            var m2 = Runtime.__MapperRegistry.GetRequired<TChild2>();
            var m3 = Runtime.__MapperRegistry.GetRequired<TChild3>();
            var m4 = Runtime.__MapperRegistry.GetRequired<TChild4>();
            var m5 = Runtime.__MapperRegistry.GetRequired<TChild5>();
            return __db.ExecuteParentChildTreeAsync(req, pm, m1, m2, m3, m4, m5,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);
        }

        #endregion
    }

    #endregion

    #region =============================( الواجهة الثابتة CRUD للتوافق العكسي )=============================

    public static class CRUD
    {
        private static sCRUD? __service;
        private static readonly Lock __lock = new();

        public static void Configure(sCRUD service)
        {
            lock (__lock) __service = service ?? throw new ArgumentNullException(nameof(service));
        }

        public static void Configure(string connectionString, IErrorLogger? logger = null)
        {
            var sinkDir = Path.Combine(AppContext.BaseDirectory, "Logs");
            logger ??= new sCompositeLogger(
                new sConsoleLogSink(enLogLevel.Warning),
                new sFileLogSink(sinkDir, enLogLevel.Warning));

            var provider = new sStaticConnectionStringProvider(connectionString);
            var retry = new sDefaultRetryPolicy(logger);
            var builder = new sSqlQueryBuilder();
            var exec = new sSqlExecutor(provider, retry, logger);
            Configure(new sCRUD(exec, builder));
        }

        private static sCRUD __Service
            => __service ?? throw new InvalidOperationException("CRUD.Configure(...) يجب استدعاؤه قبل الاستخدام.");

        private static dtoSqlRequest __Req(string q, SqlParams? p, CommandType t, byte a, ushort d)
            => new(q, p, t, a, d);

        #region ------------------( الإضافة )------------------

        public static Task<(bool success, int? data)> AddAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.AddAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( القيمة القياسية )------------------

        public static Task<(bool success, T? data)> GetScalarValueAsync<T>(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetScalarValueAsync<T>(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( عمود واحد )------------------

        public static Task<(bool success, List<T>? data)> GetColumnValuesAsync<T>(
            string query, string columnName, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetColumnValuesAsync<T>(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), columnName);

        #endregion

        #region ------------------( قراءة عنصر واحد )------------------

        /// <summary>مع مابر</summary>
        public static Task<(bool success, T? data)> GetAsync<T>(
            string query, Func<SqlDataReader, T> mapper, SqlParams? sqlParams,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), mapper);

        /// <summary>بدون مابر</summary>
        public static Task<(bool success, T? data)> GetOneAsync<T>(
            string query, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAsync<T>(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, T? data)> GetByColumnValueAsync<T>(
            string query, Func<SqlDataReader, T> mapper, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetByColumnValueAsync(query, mapper, columnName, columnValue, type);

        public static Task<(bool success, T? data)> GetOneByColumnValueAsync<T>(
            string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetByColumnValueAsync<T>(query, columnName, columnValue, type);

        #endregion

        #region ------------------( قاموس )------------------

        public static Task<(bool success, Dictionary<TKey, TValue>? data)> GetDictionaryAsync<TKey, TValue>(
            string query, Func<SqlDataReader, TKey> keyMapper, Func<SqlDataReader, TValue> valueMapper,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where TKey : notnull where TValue : class
            => __Service.GetDictionaryAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                keyMapper, valueMapper);

        #endregion

        #region ------------------( القوائم والجداول )------------------

        /// <summary>مع مابر</summary>
        public static Task<(bool success, List<T>? data)> GetAllAsListAsync<T>(
            string query, Func<SqlDataReader, T> mapper, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAllAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), mapper);

        /// <summary>بدون مابر</summary>
        public static Task<(bool success, List<T>? data)> GetAllAsync<T>(
            string query, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            where T : class
            => __Service.GetAllAsync<T>(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, DataTable? data)> GetAllAsDataTableAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetDataTableAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, Dictionary<string, DataTable>? data)> GetTablesAsync(
            string query, List<string> tablesName, SqlParams? sqlParams = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.GetTablesAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), tablesName);

        #endregion

        #region ------------------( التحديث والحذف )------------------

        public static Task<(bool success, bool? data)> UpdateAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.UpdateAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, bool? data)> DeleteAsync(
            string query, string columnName, object columnValue,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.DeleteAsync(query, columnName, columnValue, userColumnName, userId, type);

        public static Task<(bool success, bool? data)> DeleteAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.DeleteAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( الوجود )------------------

        public static Task<(bool success, bool? data)> IsExistAsync(
            string query, string columnName, object columnValue,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.IsExistAsync(query, columnName, columnValue, type);

        public static Task<(bool success, bool? data)> IsExistAsync(
            string query, SqlParams sqlParams, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.IsExistAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        public static Task<(bool success, bool? data)> IsExistTypedAsync(
            string query, SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.IsExistAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds));

        #endregion

        #region ------------------( المعاملة )------------------

        public static Task<(bool success, bool? data)> ExecuteBatchOperationsAsync(
            List<(string query, SqlParams sqlParams, CommandType type)> commands)
        {
            ArgumentNullException.ThrowIfNull(commands);
            var reqs = commands.Select(c => new dtoSqlRequest(c.query, c.sqlParams, c.type)).ToArray();
            return __Service.ExecuteBatchOperationsAsync(reqs);
        }

        #endregion

        #region ------------------( الدفعي )------------------

        public static Task<(bool success, bool? data)> AddRecordsAsync(
            string query, string tableName, List<Dictionary<string, object>> records,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.AddRecordsAsync(query, tableName, records, userColumnName, userId, type);

        public static Task<(bool success, bool? data)> UpdateRecordsAsync(
            string query, string tableName, string columnName, List<int> ids,
            Dictionary<string, object> updateValues, string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.UpdateRecordsAsync(query, tableName, columnName, ids, updateValues, userColumnName, userId, type);

        public static Task<(bool success, bool? data)> DeleteRecordsByIdsAsync(
            string query, string tableName, string columnName, List<int> ids,
            string? userColumnName = null, int? userId = null,
            CommandType type = CommandType.Text,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
            => __Service.DeleteRecordsByIdsAsync(query, tableName, columnName, ids, userColumnName, userId, type);

        #endregion

        #region ------------------( النتائج المتعددة )------------------

        public static Task<(bool success, List<T1>? a, List<T2>? b)>
            GetListsAsync<T1, T2>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2);

        public static Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c)>
            GetListsAsync<T1, T2, T3>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2, Func<SqlDataReader, T3> m3,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class where T3 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2, m3);

        public static Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d)>
            GetListsAsync<T1, T2, T3, T4>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class where T3 : class where T4 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2, m3, m4);

        public static Task<(bool success, List<T1>? a, List<T2>? b, List<T3>? c, List<T4>? d, List<T5>? e)>
            GetListsAsync<T1, T2, T3, T4, T5>(
                string query, Func<SqlDataReader, T1> m1, Func<SqlDataReader, T2> m2,
                Func<SqlDataReader, T3> m3, Func<SqlDataReader, T4> m4, Func<SqlDataReader, T5> m5,
                SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
                byte retryAttempts = 5, ushort retryDelayMilliseconds = 500)
                where T1 : class where T2 : class where T3 : class where T4 : class where T5 : class
            => __Service.GetListsAsync(__Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds), m1, m2, m3, m4, m5);

        #endregion

        #region ------------------( شجرة الأب والأبناء )------------------

        /// <summary>مع مابرز</summary>
        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            string query,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild> childMapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, childMapper, parentKeySelector, childForeignKeySelector, ct);

        /// <summary>بدون مابرز — يستخدم [GenerateMappersFor]</summary>
        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild, object?> childForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, childForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 2 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            string query,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 3 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            string query,
            Func<SqlDataReader, TParent> parentMapper,
            Func<SqlDataReader, TChild1> child1Mapper,
            Func<SqlDataReader, TChild2> child2Mapper,
            Func<SqlDataReader, TChild3> child3Mapper,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper, child3Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 4 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            string query,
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
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 5 أبناء - مع مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            string query,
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
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentMapper, child1Mapper, child2Mapper, child3Mapper, child4Mapper, child5Mapper,
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 2 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 3 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 4 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, ct);

        #endregion

        #region ------------------( شجرة: 5 أبناء - بدون مابرز )------------------

        public static Task<(bool success, List<TParent>? data)> GetParentChildTreeAsync<TParent, TChild1, TChild2, TChild3, TChild4, TChild5>(
            string query,
            Func<TParent, object?> parentKeySelector,
            Func<TChild1, object?> child1ForeignKeySelector,
            Func<TChild2, object?> child2ForeignKeySelector,
            Func<TChild3, object?> child3ForeignKeySelector,
            Func<TChild4, object?> child4ForeignKeySelector,
            Func<TChild5, object?> child5ForeignKeySelector,
            SqlParams? sqlParams = null, CommandType type = CommandType.StoredProcedure,
            byte retryAttempts = 5, ushort retryDelayMilliseconds = 500,
            CancellationToken ct = default)
            where TParent : class where TChild1 : class where TChild2 : class where TChild3 : class where TChild4 : class where TChild5 : class
            => __Service.GetParentChildTreeAsync(
                __Req(query, sqlParams, type, retryAttempts, retryDelayMilliseconds),
                parentKeySelector, child1ForeignKeySelector, child2ForeignKeySelector, child3ForeignKeySelector, child4ForeignKeySelector, child5ForeignKeySelector, ct);

        #endregion
    }

    #endregion
}

namespace DBHelper.Runtime
{
    /// <summary>مخزن المابرز المولّدة</summary>
    internal static class __MapperRegistry
    {
        private static readonly ConcurrentDictionary<Type, Delegate> __map = new();

        public static void Register<T>(Func<SqlDataReader, T> mapper) where T : class
        {
            ArgumentNullException.ThrowIfNull(mapper);
            __map[typeof(T)] = mapper;
        }

        public static Func<SqlDataReader, T>? Get<T>() where T : class
            => __map.TryGetValue(typeof(T), out var d) ? (Func<SqlDataReader, T>)d : null;

        public static Func<SqlDataReader, T> GetRequired<T>() where T : class
        {
            var mapper = Get<T>();
            if (mapper is not null) return mapper;
            throw new InvalidOperationException(
                $"Mapper for {typeof(T).Name} is not registered. " +
                $"Add [GenerateMappersFor(typeof({typeof(T).Name}))] to a partial class in your project and rebuild.");
        }
    }

    /// <summary>مخزن أفعال إرفاق الأبناء بالآباء</summary>
    internal static class __ParentChildRegistryCache
    {
        private static readonly ConcurrentDictionary<(Type Parent, Type Child), Delegate> __map = new();

        public static void Register<TParent, TChild>(Action<TParent, TChild> action)
            where TParent : class where TChild : class
        {
            ArgumentNullException.ThrowIfNull(action);
            __map[(typeof(TParent), typeof(TChild))] = action;
        }

        public static Action<TParent, TChild>? Get<TParent, TChild>()
            where TParent : class where TChild : class
            => __map.TryGetValue((typeof(TParent), typeof(TChild)), out var d)
                ? (Action<TParent, TChild>)d
                : null;
    }
}

