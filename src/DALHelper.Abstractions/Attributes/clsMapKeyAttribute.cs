namespace DALHelper.Abstractions;

/// <summary>
/// يحدد صراحة خاصية المفتاح الأساسي لكيان ما حتى يستخدمها مولد الماپر
/// </summary>
/// <remarks>
/// مطلوب فقط عندما يملك النوع خاصية قائمة من نوع واحد لكثير ولا يمكن استنتاج المفتاح بالاصطلاح
/// اصطلاح المولد بالترتيب هو خاصية اسمها آي دي حرفيا ثم خاصية اسمها اسم النوع متبوع بآي دي ثم إذا بقيت خاصية واحدة فقط تنتهي بآي دي تؤخذ هي
/// عندما لا تتطابق أي قاعدة أو تتطابق أكثر من قاعدة يظهر المولد تشخيص وقت الترجمة برقم إيدال زيرو زيرو تو
/// </remarks>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class clsMapKeyAttribute : Attribute
{
}
