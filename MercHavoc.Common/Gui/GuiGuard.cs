using System;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Common.Gui;

/// <summary>
///     Runs an <c>OnGUI</c> draw path so that a failure in it is logged once rather than on every IMGUI event, and
///     leaves <c>GUI.matrix</c>, <c>GUI.enabled</c> and <c>GUI.color</c> as it found them. A failure is logged again only
///     after the path has drawn without one. While a screen covers the HUD (<see cref="HudCover" />) the path doesn't run.
/// </summary>
public sealed class GuiGuard(ILogger logger, string what, Action draw)
{
    private bool _failing;

    /// <summary>Runs the draw path; call from <c>OnGUI</c>.</summary>
    public void Run()
    {
        if (HudCover.Active)
            return;

        var matrix = GUI.matrix;
        var enabled = GUI.enabled;
        var color = GUI.color;
        try
        {
            draw();
            _failing = false;
        }
        catch (ExitGUIException)
        {
            throw;
        }
        catch (Exception e)
        {
            if (!_failing)
                logger.Error($"Could not draw {what}; further failures are not logged until it draws again", e);
            _failing = true;
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.enabled = enabled;
            GUI.color = color;
        }
    }
}
