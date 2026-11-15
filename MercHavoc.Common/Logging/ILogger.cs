using System;

namespace MercHavoc.Common.Logging;

/// <summary>
///     Logging abstraction shared by the MercHavoc plugins, implemented on top of BepInEx.
/// </summary>
public interface ILogger
{
    /// <summary>Logs a debug message.</summary>
    void Debug(string message);

    /// <summary>Logs an informational message.</summary>
    void Info(string message);

    /// <summary>Logs a warning.</summary>
    void Warn(string message);

    /// <summary>Logs an error.</summary>
    void Error(string message);

    /// <summary>Logs an error with its exception.</summary>
    void Error(string message, Exception exception);
}
