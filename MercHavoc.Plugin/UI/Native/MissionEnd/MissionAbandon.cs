using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.MissionEnd;

/// <summary>
///     The escape menu's Exit during a contract's mission in merc mode ends it through the mission's end screen, as
///     every other ending does, once the Exit's ending is recorded (<see cref="ContractRun.RecordExit" />, by
///     <see cref="Patches.UiEscapeMenuManagerPatch" />): the escape menu closes and stays shut, the end screen shows
///     (<see cref="RewardPanelHandler.LoadRewardsPanel" />) with the contract's debrief (<see cref="MissionEndScreen" />),
///     the game pauses, and the screen's "Return to Base" leaves the mission.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(RewardPanelHandler), nameof(RewardPanelHandler.LoadRewardsPanel))]
[RequiresMember(typeof(RewardPanelHandler), nameof(RewardPanelHandler._content))]
[RequiresMember(typeof(RewardPanelHandler), nameof(RewardPanelHandler._rewardPanelLoaded))]
[RequiresMember(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager.DisableMenu))]
internal static class MissionAbandon
{
    /// <summary>The self-check feature of abandoning a mission through its end screen.</summary>
    internal const string FeatureName = "Abandon through the end screen";

    private static ILogger _logger = null!;

    /// <summary>True while the escape menu's Exit abandons the mission through its end screen.</summary>
    public static bool Applies => MissionEndScreen.Applies && ContractRun.Playing && Features.IsEnabled(typeof(MissionAbandon));

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(MissionAbandon)))
            logger.Warn($"Feature '{FeatureName}' is unavailable; the escape menu's Exit leaves a contract's mission without its debrief");
    }

    /// <summary>
    ///     Shows the mission's end screen in place of <paramref name="menu" />'s Exit; returns false, with nothing changed,
    ///     when the scene has no end screen that can still show.
    /// </summary>
    public static bool Show(UiEscapeMenuManager menu)
    {
        var panel = Object.FindAnyObjectByType<RewardPanelHandler>();
        if (panel == null || panel._content == null || panel._rewardPanelLoaded)
        {
            _logger.Warn("The mission has no end screen to show; the escape menu's Exit leaves it at once");
            return false;
        }

        _logger.Info("The escape menu's Exit ends the contract's mission; showing its end screen");
        if (menu.PanelOpen)
            menu.ToggleWindow();
        menu.DisableMenu();
        panel.LoadRewardsPanel();
        Time.timeScale = 0f;
        return true;
    }
}
