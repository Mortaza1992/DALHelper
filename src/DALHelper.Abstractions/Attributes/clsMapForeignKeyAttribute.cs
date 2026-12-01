namespace DALHelper.Abstractions;

/// <summary>
/// يوضع فوق خاصية بكيان ابن حتى يحدد صراحة العمود الذي يربط كل صف ابن بأبيه
/// </summary>
/// <remarks>
/// مطلوب فقط عندما يفشل الاصطلاح اصطلاح المولد بالترتيب هو خاصية اسمها اسم نوع الأب متبوع بآي دي ثم خاصية اسمها يطابق اسم المفتاح الأساسي المحلول عند الأب
/// عندما لا تتطابق أي قاعدة يظهر المولد تشخيص وقت الترجمة برقم إيدال زيرو زيرو ثري
/// </remarks>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class clsMapForeignKeyAttribute : Attribute
{
}
