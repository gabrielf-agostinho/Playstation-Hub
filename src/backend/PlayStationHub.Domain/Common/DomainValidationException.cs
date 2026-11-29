namespace PlayStationHub.Domain.Common;

public sealed class DomainValidationException : Exception
{
    public DomainValidationException(string field, string message)
        : base(message)
    {
        Field = field;
    }

    public DomainValidationException()
    {
        Field = string.Empty;
    }

    public DomainValidationException(string message)
        : base(message)
    {
        Field = string.Empty;
    }

    public DomainValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
        Field = string.Empty;
    }

    public string Field { get; }
}
