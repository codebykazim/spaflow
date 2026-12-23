namespace SpaFlow.Domain;

public enum ErrorKind { Unauthorized, NotFound, Conflict, Rule }

/// <summary>An expected failure with a stable code that is safe to show to the client.</summary>
public sealed class AppException(ErrorKind kind, string code, string message) : Exception(message)
{
    public ErrorKind Kind { get; } = kind;
    public string Code { get; } = code;

    public static AppException NotFound() => new(ErrorKind.NotFound, "resource.not_found", "The item was not found.");
}
