using System;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Merc mode's rule that missions run only as contracts. A mission loads only as the accepted contract's mission
///     (<see cref="ContractRun.Active" />) or through <see cref="LoadUncontracted" />, a debug aid. The strategic map
///     lists contracts instead of missions (<see cref="UI.Native.Contracts.ContractBoardMap" />); a mission picked there
///     anyway points the player to the map's contracts, and a replay returns to base instead, since the contract settles
///     as its mission is left; the end screen's replay buttons are labelled
///     <see cref="ReplayLabel" />. The rule holds while contracts are available.
/// </summary>
[Feature(ContractRun.FeatureName)]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector.OnMissionSelected))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.ExitMission))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnMissionSceneLoaded))]
internal static class ContractOnlyMissions
{
    /// <summary>Why a mission without a contract doesn't launch.</summary>
    public const string LaunchRefusal = "In merc mode missions run as contracts: accept one on the Strategic Map.";

    /// <summary>Why a replay returned to base.</summary>
    public const string ReplayRefusal = "A contract's mission can't be replayed: accept the next contract on the Strategic Map.";

    /// <summary>The label of the end screen's replay buttons in merc mode.</summary>
    public const string ReplayLabel = "To Base";

    private const string ReplayMethod = nameof(SceneLoadHandler.ReplayMissionScene);

    private static ILogger _logger = null!;
    private static bool _uncontracted;

    /// <summary>True while the rule holds: an outfit is being played in merc mode and contracts are available.</summary>
    public static bool Applies => MercMode.State.IsActive && ActiveOutfit.Company != null && ContractRun.Available;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!ContractRun.Available)
            return;
        MissionSelector.OnMissionSelected += _ => OnMapPick();
        SceneLoadManager.OnMissionSceneLoaded += RelabelReplayButtons;
    }

    /// <summary>Why a mission can't launch now, for the player, or null if it can.</summary>
    public static string? Refusal() => Applies && !ContractRun.Active && !_uncontracted ? LaunchRefusal : null;

    /// <summary>Loads the selected mission without a contract. A debug aid; the mission earns nothing.</summary>
    public static void LoadUncontracted(SceneLoadManager sceneLoadManager)
    {
        _uncontracted = true;
        try
        {
            sceneLoadManager.LoadMissionScene();
        }
        finally
        {
            _uncontracted = false;
        }
    }

    /// <summary>Leaves the mission through the game's exit flow, as the end screen's "Return to Base" does.</summary>
    public static void ReturnToBase()
    {
        _logger.Info("Replay refused in merc mode; returning to base");
        Notify(ReplayRefusal);
        Time.timeScale = 1f;
        PlayerExitHandler.ExitMission();
    }

    // Labels the loaded mission's replay buttons, also on panels not shown yet, as returning to base. Their localized
    // label is switched off so it doesn't write the game's text back.
    private static void RelabelReplayButtons()
    {
        if (!Applies)
            return;

        try
        {
            var relabelled = 0;
            foreach (var button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var label = Replays(button) ? button.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                if (label == null)
                    continue;
                foreach (var localized in label.GetComponents<LocalizeStringEvent>())
                    localized.enabled = false;
                label.text = ReplayLabel;
                relabelled++;
            }

            if (relabelled == 0)
                _logger.Warn("Found no replay button in the mission scene; its label stays as it is");
        }
        catch (Exception e)
        {
            _logger.Error("Failed to relabel the mission's replay buttons", e);
        }
    }

    private static bool Replays(Button button)
    {
        for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            if (button.onClick.GetPersistentTarget(i) is SceneLoadHandler && button.onClick.GetPersistentMethodName(i) == ReplayMethod)
                return true;
        return false;
    }

    private static void OnMapPick()
    {
        if (Applies)
            Notify(LaunchRefusal);
    }

    private static void Notify(string message)
    {
        var hub = HubMenu.Instance;
        if (hub != null)
            hub.Notify(message);
    }
}
