using System.Collections.Generic;
using System.Linq;
using DataManager;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.GameMode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     Drives a mission through the game's own flow: select and load, finish (end screen), exit (after-mission
///     handlers). Merc mode only, since loading and exiting a mission write the active save.
/// </summary>
internal sealed class MissionCommand : ICommand
{
    public string Name => "merc-mission";

    public string Usage => "list | start <index> | finish | exit";

    public string Description => "Lists, starts, finishes or exits a mission through the game's flow (merc mode only).";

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

        var mission = missions[index];
        missionManager.SelectMission(mission);
        sceneLoadManager.LoadMissionScene();
        return $"Loading mission '{mission.MissionName}'";
    }

    private static List<MissionData> Missions()
    {
        var manager = Object.FindAnyObjectByType<MissionDataManager>();
        if (manager == null)
            throw new CommandException("The game's managers are not loaded yet");
        return manager._missionData.Missions.Where(m => m != null).ToList();
    }
}
