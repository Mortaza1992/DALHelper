namespace DALHelper.Abstractions;

/// <summary>
/// يرمى فقط عندما يكون خيار الرمي عند الخطا صحيح وهو الافتراضي بوضع ديبج يحمل نفس clsDbOperationError الذي كان سيجده المستدعي بنتيجة فاشلة فلا شي يضيع باختيار الرمي
/// </summary>
public sealed class clsDbOperationException : Exception
{
    public clsDbOperationError OperationError { get; }

    public clsDbOperationException(clsDbOperationError operationError)
        : base(operationError.Message, operationError.Exception)
    {
        OperationError = operationError;
    }
}
