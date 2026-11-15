using System;
using BepInEx.Logging;

namespace MercHavoc.Common.Logging;

/// <summary>
///     Exposes a BepInEx <see cref="ManualLogSource" /> as an <see cref="ILogger" />.
/// </summary>
public sealed class BepInExLoggerAdapter(ManualLogSource logger) : ILogger
{
    public void Debug(string message) => logger.LogDebug(message);

    public void Info(string message) => logger.LogInfo(message);

    public void Warn(string message) => logger.LogWarning(message);

    public void Error(string message) => logger.LogError(message);

    public void Error(string message, Exception exception) => logger.LogError($"{message}{Environment.NewLine}{exception}");
}
