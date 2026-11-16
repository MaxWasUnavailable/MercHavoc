using System.Collections.Generic;
using System.Linq;
using DataManager;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     Drives a mission through the game's own flow: select and load, finish (end screen), exit (after-mission
///     handlers), and the player's unit destroyed. Merc mode only, since loading and exiting a mission write the active
///     save. <c>start</c> loads the mission without a contract, past merc mode's contract-only rule
///     (<see cref="ContractOnlyMissions" />).
/// </summary>
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
internal sealed class MissionCommand : ICommand
{
    public string Name => "merc-mission";

    public string Usage => "list | start <index> | finish | exit | die";

    public string Description =>
        "Lists, starts (without a contract, for testing), finishes or exits a mission through the game's flow, or destroys " +
        "the player's unit through its own health so the game's death flow runs (merc mode only).";

    public string Execute(IReadOnlyList<string> args)
    {
        if (!MercMode.State.IsActive)
            throw new CommandException($"{Name} runs only in merc mode");

        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "")
        {
            case "list":
                return string.Join("\n", Missions().Select((m, i) => $"{i}: {m.MissionName} ({m.MissionStatus})"));
            case "start":
                return Start(args);
            case "finish":
                PlayerExitHandler.FinishMission();
                return "Mission finished";
            case "exit":
                Time.timeScale = 1f;
                PlayerExitHandler.ExitMission();
                return "Mission exited";
            case "die":
                return Die();
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static string Start(IReadOnlyList<string> args)
    {
        var missions = Missions();
        if (args.Count < 2 || !int.TryParse(args[1], out var index) || index < 0 || index >= missions.Count)
            throw new CommandException($"Usage: merc-mission start <0..{missions.Count - 1}>");

        var missionManager = Object.FindAnyObjectByType<MissionDataManager>();
        var sceneLoadManager = Object.FindAnyObjectByType<SceneLoadManager>();
        if (missionManager == null || sceneLoadManager == null)
            throw new CommandException("The game's managers are not loaded yet");

        if (UnitBay.DeployRefusal() is { } refusal)
            throw new CommandException(refusal);

        var mission = missions[index];
        missionManager.SelectMission(mission);
        ContractOnlyMissions.LoadUncontracted(sceneLoadManager);
        return $"Loading mission '{mission.MissionName}' without a contract";
    }

    // Deals the player's unit its remaining health as damage, so it dies through the game's own health and death flow.
    private static string Die()
    {
        var player = Object.FindAnyObjectByType<PlayerHealthHandler>();
        var health = player == null ? null : player.GetComponent<HealthHandler>();
        if (health == null)
            throw new CommandException("No player unit in the scene");
        if (health.IsDead)
            throw new CommandException("The player's unit is already destroyed");

        var damage = health._currentHealth;
        health.ApplyDamage(damage);
        return $"Dealt {damage:0} damage to the player's unit";
    }

    private static List<MissionData> Missions()
    {
        var manager = Object.FindAnyObjectByType<MissionDataManager>();
        if (manager == null)
            throw new CommandException("The game's managers are not loaded yet");
        return manager._missionData.Missions.Where(m => m != null).ToList();
    }
}
