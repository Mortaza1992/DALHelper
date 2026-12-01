namespace DALHelper.Abstractions;

/// <summary>زوج اسم وقيمة موحد جاهز للربط بأمر خاص بمزود ما</summary>
public readonly record struct DbParameterValue(string Name, object? Value);
