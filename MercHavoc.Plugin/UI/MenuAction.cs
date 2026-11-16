using System;
using MercHavoc.Common.Logging;

namespace MercHavoc.Plugin.UI;

/// <summary>Runs a menu action and turns its failure into a message for the player.</summary>
internal static class MenuAction
{
    /// <summary>
    ///     Runs <paramref name="action" /> and returns null, or the message to show if it failed: an
    ///     <see cref="InvalidOperationException" />'s own message, otherwise a generic one with the error logged.
    /// </summary>
    public static string? Run(Action action, ILogger logger)
    {
        try
        {
            action();
            return null;
        }
        catch (InvalidOperationException e)
        {
            logger.Warn(e.Message);
            return e.Message;
        }
        catch (Exception e)
        {
            logger.Error("Merc-mode menu action failed", e);
            return $"Something went wrong: {e.Message}";
        }
    }
}
