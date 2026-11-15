using System;
using BepInEx.Logging;
using MercHavoc.Core.Logging;

namespace MercHavoc.Plugin.Logging;

/// <summary>
///     Exposes a BepInEx <see cref="ManualLogSource" /> as a domain <see cref="ILogger" />.
/// </summary>
internal sealed class BepInExLoggerAdapter(ManualLogSource logger) : ILogger
{
    public void Debug(string message) => logger.LogDebug(message);

    public void Info(string message) => logger.LogInfo(message);

    public void Warn(string message) => logger.LogWarning(message);

    public void Error(string message) => logger.LogError(message);

    public void Error(string message, Exception exception) => logger.LogError($"{message}{Environment.NewLine}{exception}");
}
