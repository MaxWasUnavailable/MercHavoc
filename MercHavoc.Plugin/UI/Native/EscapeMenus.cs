using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The escape menu of a canvas, for what takes no keys while the menu is open in front of it. A class that uses it
///     declares <c>PanelNavigation._escapeMenuManager</c> as a requirement of its feature.
/// </summary>
internal static class EscapeMenus
{
    /// <summary>
    ///     The menu Escape opens over the root canvas <paramref name="part" /> is in, or null. The main game menu's canvas holds
    ///     a second one that never opens, so it can't be looked up by its type.
    /// </summary>
    public static UiEscapeMenuManager? Of(Component part)
    {
        var canvas = part.GetComponentInParent<Canvas>(true);
        var navigation = canvas == null ? null : canvas.rootCanvas.GetComponentInChildren<PanelNavigation>();
        return navigation == null || navigation._escapeMenuManager == null ? null : navigation._escapeMenuManager;
    }
}
