using System;
using System.Linq;
using DataManager;
using MercHavoc.Common.Logging;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     Lifts the vanilla unlock gating in merc mode: every item is listed in the vehicle builder and every mission is
///     selectable. Hooks the events the game raises after each unlock check, so the lists stay complete whenever the
///     game rebuilds them.
/// </summary>
internal static class VanillaUnlocks
{
    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        // Subscribed before any game listener, so those see the complete lists.
        ItemDataManager.OnItemsChanged += UnlockAllItems;
        MissionDataManager.OnUnlocksChanged += UnlockAllMissions;
    }

    private static void UnlockAllItems()
    {
        if (!MercMode.State.IsActive)
            return;

        try
        {
            var manager = Object.FindAnyObjectByType<ItemDataManager>();
            var itemsData = manager == null ? null : manager._itemsData;
            if (itemsData == null)
            {
                _logger.Warn("No item data found; the vehicle builder keeps the vanilla unlocks");
                return;
            }

            itemsData.UnlockedItems = itemsData.Items.Where(item => item != null).Distinct().ToList();
        }
        catch (Exception e)
        {
            _logger.Error("Failed to unlock all items; the vehicle builder keeps the vanilla unlocks", e);
        }
    }

    private static void UnlockAllMissions()
    {
        if (!MercMode.State.IsActive)
            return;

        try
        {
            var manager = Object.FindAnyObjectByType<MissionDataManager>();
            var missionsData = manager == null ? null : manager._missionData;
            if (missionsData == null)
            {
                _logger.Warn("No mission data found; missions keep the vanilla unlocks");
                return;
            }

            // Overwrites Completed and Special too. The vanilla states come back on the game's next unlock check
            // (UnlockDataManager.OnUnlockUpdate), which runs when the managers load outside merc mode.
            var missions = missionsData.Missions.Where(mission => mission != null).Distinct().ToList();
            foreach (var mission in missions)
                mission.MissionStatus = MissionData.Status.Available;
            missionsData.UnlockedMissions = missions;
        }
        catch (Exception e)
        {
            _logger.Error("Failed to unlock all missions; missions keep the vanilla unlocks", e);
        }
    }
}
