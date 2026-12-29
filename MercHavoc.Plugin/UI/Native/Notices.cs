using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Contracts;
using UnityEngine.SceneManagement;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Notices for the player from outside a page's actions, such as a refused refit or mission launch. A notice shows on
///     the refusal line of the open contract window, under the map's offers, or on that of the tab shown
///     (<see cref="TabRoot" />), until the next action there. One that can't show yet (a mission's end) waits for the next
///     map or tab shown, and is dropped on the way back to the title screen.
/// </summary>
internal static class Notices
{
    private static string? _pending;

    internal static void Initialize() => SceneManager.sceneLoaded += (scene, _) =>
    {
        if (scene.name == SessionFlow.TitleScene)
            _pending = null;
    };

    /// <summary>Shows <paramref name="message" /> on the map or on the refusal line of the tab shown.</summary>
    public static void Show(string message)
    {
        if (ContractBoardMap.ShowNotice(message))
            return;
        _pending = message;
        MenuTabs.Refresh();
    }

    /// <summary>The notice waiting to be shown, which the caller now shows, or null.</summary>
    internal static string? Take()
    {
        var notice = _pending;
        _pending = null;
        return notice;
    }
}
