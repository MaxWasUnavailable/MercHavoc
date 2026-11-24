namespace MercHavoc.Common.Gui;

/// <summary>
///     Whether a screen covers the mission's HUD. IMGUI draws over every canvas, so the HUD's draw paths
///     (<see cref="GuiGuard" />) draw nothing meanwhile.
/// </summary>
public static class HudCover
{
    /// <summary>True while a screen covers the HUD.</summary>
    public static bool Active { get; set; }
}
