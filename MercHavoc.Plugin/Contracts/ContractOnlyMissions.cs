using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Merc mode's rule that missions run only as contracts. A mission loads only as the accepted contract's mission
///     (<see cref="ContractRun.Active" />) or through <see cref="LoadUncontracted" />, a debug aid. A mission picked on
///     the strategic map points the player to the hub's Contracts tab, and a replay returns to base instead, since the
///     contract settles as its mission is left. The rule holds while contracts are available.
/// </summary>
[Feature(ContractRun.FeatureName)]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector.OnMissionSelected))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.ExitMission))]
internal static class ContractOnlyMissions
{
    /// <summary>Why a mission without a contract doesn't launch.</summary>
    public const string LaunchRefusal = "In merc mode missions run as contracts: accept one on the hub's Contracts tab.";

    /// <summary>Why a replay returned to base.</summary>
    public const string ReplayRefusal = "A contract's mission can't be replayed: accept the next contract on the hub's Contracts tab.";

    private static ILogger _logger = null!;
    private static bool _uncontracted;

    /// <summary>True while the rule holds: an outfit is being played in merc mode and contracts are available.</summary>
    public static bool Applies => MercMode.State.IsActive && ActiveOutfit.Company != null && ContractRun.Available;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (ContractRun.Available)
            MissionSelector.OnMissionSelected += _ => OnMapPick();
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
