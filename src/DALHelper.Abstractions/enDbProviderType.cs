namespace DALHelper.Abstractions;

/// <summary>
/// المزودون الأربعة المسجلون فعليا بسجل المزودين المشترك clsDbProviderRegistry والمستهلكون عبر clsDatabaseProvider
/// إضافة مزود خامس يشارك بهذا التعداد لا يحتاج أي تعديل هنا على الأساسيات أو الكور بل فقط إضافة عضو جديد وربط مشروع المزود الجديد
/// </summary>
public enum enDbProviderType
{
    SqlServer,
    MySql,
    Oracle,
    PostgreSql
}
