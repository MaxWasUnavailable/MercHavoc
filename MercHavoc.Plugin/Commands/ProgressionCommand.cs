using System.Collections.Generic;
using System.Linq;
using DataManager;
using ManagerData;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.GameMode;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Commands;

internal sealed class ProgressionCommand : ICommand
{
    public string Name => "merc-progression";

    public string Usage => "[reward | credit]";

    public string Description =>
        "Shows unlocked items and missions, resources and reward rows. 'reward' gives the selected (or first) " +
        "mission's reward; 'credit' runs the after-mission resource crediting (both merc mode only).";

    public string Execute(IReadOnlyList<string> args)
    {
        var action = args.Count > 0 ? args[0].ToLowerInvariant() : "";
        var prefix = action switch
        {
            "" => "",
            "reward" => GiveMissionReward(),
            "credit" => CreditResources(),
            _ => throw new CommandException($"Unknown action '{args[0]}'. Usage: {Name} {Usage}")
        };
        return prefix + Status();
    }

    private static string GiveMissionReward()
    {
        if (!MercMode.State.IsActive)
            throw new CommandException("'reward' runs only in merc mode");

        var missions = Find<MissionDataManager>()._missionData;
        var mission = missions.SelectedMission != null && missions.SelectedMission.Reward != null
            ? missions.SelectedMission
            : missions.Missions.FirstOrDefault(m => m != null && m.Reward != null);
        if (mission == null)
            throw new CommandException("No mission with a reward found");

        mission.Reward.GiveReward();
        return $"gave reward of mission '{mission.MissionName}'\n";
    }

    private static string CreditResources()
    {
        // Outside merc mode the crediting step writes the vanilla save.
        if (!MercMode.State.IsActive)
            throw new CommandException("'credit' runs only in merc mode");

        Find<PlayerInventoryDataManager>().HandleMissionReward();
        return "ran the after-mission resource crediting\n";
    }

    private static string Status()
    {
        var items = Find<ItemDataManager>()._itemsData;
        var missions = Find<MissionDataManager>()._missionData.Missions.Where(m => m != null).ToList();
        var inventory = Find<PlayerInventoryDataManager>()._inventory.Resources;
        var rewardRows = Find<RewardDataManager>()._rewardsData.RewardRows ?? [];

        return string.Join("\n",
            $"items: {items.UnlockedItems?.Count ?? 0}/{items.Items.Count(i => i != null)} unlocked",
            $"missions: {missions.Count(m => m.MissionStatus != MissionData.Status.Unavailable)}/{missions.Count} selectable",
            $"resources: {Format(inventory)}",
            $"reward-rows: {(rewardRows.Count == 0 ? "none" : string.Join("; ", rewardRows.Select(Format)))}",
            $"hidden-ui: {VanillaProgressionUi.Describe()}");
    }

    private static string Format(RewardsData.RewardRow row) => $"{row.Type} x{row.TimesGiven} ({Format(row.ResourceRewards)})";

    private static string Format(List<PlayerResource>? resources) =>
        resources == null || resources.Count == 0
            ? "no resources"
            : string.Join(", ", resources.Select(r => $"{(r.ResourceData == null ? "?" : r.ResourceData.Name)} {r.Amount}"));

    private static T Find<T>() where T : Object
    {
        var found = Object.FindAnyObjectByType<T>();
        if (found == null)
            throw new CommandException($"No {typeof(T).Name} loaded yet");
        return found;
    }
}
