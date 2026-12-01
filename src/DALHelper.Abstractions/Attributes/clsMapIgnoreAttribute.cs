namespace DALHelper.Abstractions;

/// <summary>
/// يستثني خاصية من عملية توليد الماپر كليا مثل خاصية محسوبة لا تخزن فعليا المولد لا يقرا ولا يعين أي خاصية موسومة بهذه السمة إطلاقا
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false, AllowMultiple = false)]
public sealed class clsMapIgnoreAttribute : Attribute
{
}
