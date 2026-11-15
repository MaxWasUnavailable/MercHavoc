using System;

namespace MercHavoc.Common.Commands;

/// <summary>Outcome of running one command line.</summary>
public sealed class CommandResult
{
    private CommandResult(bool succeeded, string message, Exception? exception)
    {
        Succeeded = succeeded;
        Message = message;
        Exception = exception;
    }

    public bool Succeeded { get; }

    public string Message { get; }

    /// <summary>The unexpected exception a command threw, if any.</summary>
    public Exception? Exception { get; }

    public static CommandResult Success(string message) => new(true, message, null);

    public static CommandResult Failure(string message, Exception? exception = null) => new(false, message, exception);
}
