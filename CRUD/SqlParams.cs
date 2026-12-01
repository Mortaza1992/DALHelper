using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Server;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Xml;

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
    /// <remarks>
    /// <code>
    /// var p = new SqlParams()
    ///     .AddInt("Id", 5)
    ///     .AddNullableString("Name", null)
    ///     .AddOutput("Total", SqlDbType.Int);
    /// </code>
    /// </remarks>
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
