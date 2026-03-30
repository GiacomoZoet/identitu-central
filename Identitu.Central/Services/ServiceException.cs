namespace Identitu.Central.Services;

public class ServiceException : Exception
{
    public string ErrorCode { get; }

    public ServiceException(string errorCode, string message) : base(message)
    {
        ErrorCode = errorCode;
    }
}
