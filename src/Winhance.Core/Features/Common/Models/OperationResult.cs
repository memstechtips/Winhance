namespace Winhance.Core.Features.Common.Models;

public class OperationResult
{
    public bool Success { get; }
    public string? ErrorMessage { get; }
    public Exception? Exception { get; }

    private OperationResult(bool success, string? errorMessage = null, Exception? exception = null)
    {
        Success = success;
        ErrorMessage = errorMessage;
        Exception = exception;
    }

    public static OperationResult Succeeded() => new(true);
    public static OperationResult Failed(string message) => new(false, message);
    public static OperationResult Failed(string message, Exception exception) => new(false, message, exception);
}

public class OperationResult<T>
{
    public bool Success { get; }
    public T? Result { get; }
    public string? ErrorMessage { get; }
    public Exception? Exception { get; }
    public string? InfoMessage { get; }

    private OperationResult(
        bool success,
        T? result = default,
        string? errorMessage = null,
        Exception? exception = null,
        string? infoMessage = null)
    {
        Success = success;
        Result = result;
        ErrorMessage = errorMessage;
        Exception = exception;
        InfoMessage = infoMessage;
    }

    public static OperationResult<T> Succeeded(T result) => new(true, result);
    public static OperationResult<T> Failed(string message) => new(false, errorMessage: message);
    public static OperationResult<T> Failed(string message, Exception exception) => new(false, errorMessage: message, exception: exception);
    public static OperationResult<T> Cancelled(string message = "Operation was cancelled") => new(false, errorMessage: message);
    public static OperationResult<T> DeferredSuccess(T result, string infoMessage) => new(true, result, infoMessage: infoMessage);
}
