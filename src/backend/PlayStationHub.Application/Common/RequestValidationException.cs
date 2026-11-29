namespace PlayStationHub.Application.Common;

public sealed class RequestValidationException : Exception
{
    public RequestValidationException(string field, string message)
        : base(message)
    {
        Field = field;
    }

    public RequestValidationException()
    {
        Field = string.Empty;
    }

    public RequestValidationException(string message)
        : base(message)
    {
        Field = string.Empty;
    }

    public RequestValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
        Field = string.Empty;
    }

    public string Field { get; }
}
