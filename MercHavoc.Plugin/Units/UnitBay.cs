using System;
using System.Collections.Generic;
using System.Linq;
using DataManager;
using ManagerData;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Items;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.UI.Native;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The outfit's units in the game's single active loadout. The selected unit's loadout is swapped in when the
///     loadout manager starts, when another unit is selected, and when a unit becomes the selected one by being bought,
///     assembled or handed the selection; without units, the active loadout keeps its chassis with nothing fitted. What
///     the vehicle builder fitted is read back as a refit of that unit when the builder closes, when a mission loads,
///     and before another unit is selected. While the builder is open, its lists offer only the outfit's chassis and
///     the items that can still be fitted, and nothing to fit on a unit in work. A mission doesn't launch without a
///     selected unit, while the active loadout isn't on its chassis, or while it is in work, a wreck, or has a pending
///     refit that would put it in work (<see cref="DeployRefusal" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnMissionSceneLoaded))]
internal static class UnitBay
{
    /// <summary>The self-check feature of unit instances.</summary>
    public const string FeatureName = "Unit instances";

    private static ILogger _logger = null!;

    /// <summary>True if the self-check left the feature enabled.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(UnitBay));

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; outfits can't be started");
            return;
        }

        UnitVehicles.Initialize(logger);
        DebugState.Register("loadout", DescribeLoadout);
        SceneLoadManager.OnMissionSceneLoaded += CommitSafely;
        BuilderPanel.Initialize(logger);
    }

    /// <summary>
    ///     Swaps the outfit's selected unit into the loaded loadout manager's active loadout, after something other than a
    ///     refit changed its loadout or the selection; does nothing without a manager or an outfit.
    /// </summary>
    public static void SwapInSelected()
    {
        var manager = Manager();
        if (manager != null)
            SwapInSelected(manager);
    }

    /// <summary>
    ///     Swaps the outfit's selected unit into the active loadout, or empties the active loadout on its chassis when the
    ///     outfit has no units, so no lost unit's gear stays fitted; does nothing when no outfit is being played.
    /// </summary>
    public static void SwapInSelected(PlayerLoadoutManager manager)
    {
        var company = ActiveOutfit.Company;
        var data = manager._playerLoadoutData;
        if (company == null || manager._itemsData == null || data == null)
            return;

        var unit = company.SelectedUnit;
        if (unit == null)
        {
            if (data.SelectedVehicleItem != null)
                UnitLoadouts.Apply(manager, data.SelectedVehicleItem, UnitLoadout.Empty);
            return;
        }

        var vehicle = Vehicle(manager, unit);
        if (vehicle == null)
        {
            _logger.Warn($"Unit {unit} has chassis '{unit.Chassis}', which the game doesn't have; keeping the active loadout");
            return;
        }

        UnitLoadouts.Apply(manager, vehicle, unit.Loadout);
    }

    /// <summary>
    ///     Refits the selected unit with what is fitted now, then selects <paramref name="unitId" />, saving the company
    ///     if the selection changed, and swaps the unit in. An open vehicle builder switches to the unit as if its chassis
    ///     card had been picked.
    /// </summary>
    public static UnitInstance Select(int unitId)
    {
        var company = RunningCompany();
        Commit();
        SelectAndSave(company, unitId);
        SwapInAndShow();
        return company.SelectedUnit!;
    }

    /// <summary>
    ///     Swaps in the selected unit if it isn't <paramref name="previous" />, the unit selected before a change that
    ///     can select another, such as buying, assembling or adding a unit into an outfit without units. An open vehicle
    ///     builder follows. A failure is logged, not thrown, as the change itself has happened.
    /// </summary>
    public static void FollowSelection(UnitInstance? previous)
    {
        var company = ActiveOutfit.Company;
        if (company == null || company.SelectedUnit == previous)
            return;

        try
        {
            SwapInAndShow();
        }
        catch (Exception e)
        {
            _logger.Error($"Could not swap in the selected unit {company.SelectedUnit}", e);
        }
    }

    private static void SwapInAndShow()
    {
        var manager = Manager();
        if (manager == null)
            return;

        SwapInSelected(manager);
        if (manager._playerLoadoutData != null && manager._playerLoadoutData.SelectedVehicleItem != null)
            BuilderPanel.ShowVehicle(manager._playerLoadoutData.SelectedVehicleItem);
    }

    /// <summary>
    ///     Opens the vehicle builder on the selected unit, without a mission to launch. The unit is swapped in and shown
    ///     first if the active loadout isn't on its vehicle data. For a unit in work the builder's lists offer nothing to fit.
    /// </summary>
    /// <exception cref="InvalidOperationException">No running outfit, no selected unit, or not in the main game menu.</exception>
    public static void OpenBuilder()
    {
        var company = RunningCompany();
        var unit = company.SelectedUnit ?? throw new InvalidOperationException("The outfit has no units.");
        if (!SessionFlow.InHub)
            throw new InvalidOperationException("The vehicle builder only opens in the main game menu.");
        var manager = Manager();
        if (manager != null && ActiveChassis() is { } active && active != Vehicle(manager, unit))
            SwapInAndShow();
        BuilderPanel.Open();
        _logger.Info($"Opened the vehicle builder on unit {unit}");
    }

    /// <summary>
    ///     Prepares the vehicle builder's switch to <paramref name="vehicle" />: refits the selected unit with what is
    ///     fitted now, selects the outfit's unit of that chassis (the selected one if it has it), saving the company, and
    ///     stages its loadout on its vehicle data (<see cref="UnitVehicles" />). Returns the vehicle data to switch to, or
    ///     null if the outfit has no unit of that chassis, so the switch must not happen.
    /// </summary>
    public static VehicleItemData? SwitchToChassis(VehicleItemData vehicle)
    {
        var company = ActiveOutfit.Company;
        var manager = Manager();
        if (company == null || manager == null || vehicle == null)
            return vehicle;

        Commit();
        var unit = company.SelectedUnit is { } selected && selected.Chassis == vehicle.UnlockGuid
            ? selected
            : company.Units.FirstOrDefault(u => u.Chassis == vehicle.UnlockGuid);
        if (unit == null)
        {
            _logger.Warn($"The outfit has no unit with chassis '{vehicle.ItemName}'; keeping the selected unit");
            return null;
        }

        SelectAndSave(company, unit.Id);
        var unitVehicle = Vehicle(manager, unit) ?? vehicle;
        UnitLoadouts.Stage(manager, unitVehicle, unit.Loadout);
        return unitVehicle;
    }

    // Selects the unit and saves the company if that changed the selection.
    private static void SelectAndSave(Company company, int unitId)
    {
        var previous = company.SelectedUnit;
        try
        {
            company.SelectUnit(unitId);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }

        if (company.SelectedUnit != previous)
            ActiveOutfit.Save();
    }

    /// <summary>
    ///     Refits the selected unit with what is fitted in the active loadout, if that loadout is on the unit's chassis
    ///     and differs from it, saving the company (<see cref="ActiveOutfit.Refit" />). A refused refit swaps the unit's
    ///     loadout back in and tells the player why.
    ///     Returns the refit, or null if there was nothing to refit.
    /// </summary>
    public static RefitOutcome? Commit()
    {
        var company = ActiveOutfit.Company;
        var unit = company?.SelectedUnit;
        var manager = Manager();
        var data = manager == null ? null : manager._playerLoadoutData;
        if (company == null || company.HasEnded || unit == null || data == null || data.SelectedVehicleItem == null ||
            data.SelectedVehicleItem.UnlockGuid != unit.Chassis)
            return null;

        var outcome = ActiveOutfit.Refit(unit.Id, UnitLoadouts.Read(data));
        if (!outcome.Succeeded)
        {
            var refusal = RefusalMessage(company, outcome);
            _logger.Warn($"Refit of unit {unit} refused: {refusal}");
            SwapInSelected(manager!);
            Notices.Show($"{refusal} Its loadout was put back.");
        }
        else if (!outcome.Change.IsEmpty)
        {
            _logger.Info($"Refitted unit {unit}: {Describe(outcome.Change)}; {outcome.Cost} Scrip" +
                         (outcome.Job == null ? "" : $", in work until day {outcome.Job.Completes.Day}"));
        }

        return outcome;
    }

    /// <summary>
    ///     Why a mission can't launch now, for the player, or null if it can: the outfit has no units, the selected unit
    ///     is in work or a wreck, the active loadout isn't on its chassis, or the active loadout holds a refit of it
    ///     that would put it in work.
    /// </summary>
    public static string? DeployRefusal()
    {
        var company = ActiveOutfit.Company;
        if (company == null || company.HasEnded)
            return null;
        var unit = company.SelectedUnit;
        if (unit == null)
            return "The outfit has no units to deploy. Buy one in the Hub's Market.";

        var state = company.StateOf(unit);
        if (state.Readiness == UnitReadiness.InWork)
            return $"{unit.Name} is in work until {MercText.Date(state.Job!.Completes)} and can't deploy. " +
                   "Select another unit in the Unit Bay, or wait on the Hub's Timeline.";
        if (state.Readiness == UnitReadiness.Wreck)
            return $"{unit.Name} is a wreck and can't deploy until it is repaired. Repair it in the Unit Bay, or select another unit.";
        if (ActiveChassis() is { } active && active.UnlockGuid != unit.Chassis)
            return $"{unit.Name} can't deploy: the active loadout is on a {GameItems.DisplayName(active)} chassis, not on its {GameContent.Names()(unit.Chassis)}. " +
                   "Open the vehicle builder from the Unit Bay to swap it in.";
        if (Pending() is { IsEmpty: false } change && EconomyRates.Refit is { Days: > 0 } rates)
            return $"{unit.Name} has a pending refit ({Describe(change)}) that puts it in work for {rates.Days} day(s). " +
                   "Close the vehicle builder to start the refit, or undo the changes to deploy.";
        return null;
    }

    private static string RefusalMessage(Company company, RefitOutcome outcome) => outcome.Refusal switch
    {
        RefitRefusal.UnitInWork =>
            $"{outcome.Unit.Name} is in work until {MercText.Date(company.Timeline.JobOf(outcome.Unit.Id)!.Completes)} and can't be refitted.",
        RefitRefusal.StockShortfall =>
            $"The stock lacks {string.Join(", ", outcome.Shortfall.Select(item => $"{item.Count}x {GameContent.Names()(item.Item)}"))} " +
            $"to refit {outcome.Unit.Name}.",
        RefitRefusal.InsufficientFunds =>
            $"The refit of {outcome.Unit.Name} costs {MercText.Scrip(outcome.Cost)}; the outfit has {MercText.Scrip(company.Funds)}.",
        RefitRefusal.BaysBusy => $"The engineering bay is busy with {company.Timeline.Jobs.Count} job(s); {outcome.Unit.Name} can't be refitted now.",
        RefitRefusal.LockedItems =>
            $"{outcome.Unit.Name}'s locked {string.Join(", ", outcome.Unit.Changes.Locked.Items.Distinct().Select(GameContent.Names()))} can't be removed, replaced or moved.",
        _ => $"The refit of {outcome.Unit.Name} was refused."
    };

    /// <summary>Like <see cref="Commit" />, but logs a failure instead of throwing it.</summary>
    public static void CommitSafely()
    {
        try
        {
            Commit();
        }
        catch (Exception e)
        {
            _logger.Error("Could not refit the selected unit from the active loadout", e);
        }
    }

    /// <summary>
    ///     The test for what the vehicle builder's lists offer while an outfit is played: chassis the outfit has a unit
    ///     of, and equipment and modules the selected unit can still be fitted with. Null when not filtering.
    /// </summary>
    public static Func<ItemData, bool>? Offers()
    {
        var company = ActiveOutfit.Company;
        var available = Available();
        if (company == null || available == null)
            return null;

        var unit = company.SelectedUnit;
        var inWork = unit != null && company.StateOf(unit).Readiness == UnitReadiness.InWork;
        return item => item.Category switch
        {
            ItemData.ItemCategory.Vehicle => company.Units.Any(u => u.Chassis == item.UnlockGuid),
            ItemData.ItemCategory.Equipment or ItemData.ItemCategory.Module => !inWork && available(item.UnlockGuid) > 0,
            _ => true
        };
    }

    /// <summary>
    ///     How many of an item, by identifier, are left to fit on the selected unit: the stock plus what its saved
    ///     loadout holds, minus what the active loadout holds. The stock alone while the active loadout isn't on the
    ///     unit's chassis. Null when no outfit is being played.
    /// </summary>
    public static Func<string, int>? Available()
    {
        var company = ActiveOutfit.Company;
        if (company == null)
            return null;

        var unit = company.SelectedUnit;
        var manager = Manager();
        var data = manager == null ? null : manager._playerLoadoutData;
        var fitting = unit != null && data != null && data.SelectedVehicleItem != null && data.SelectedVehicleItem.UnlockGuid == unit.Chassis
            ? UnitLoadouts.Read(data)
            : null;
        return item => unit != null && fitting != null ? company.Available(unit.Id, fitting, item) : company.Stock.Count(item);
    }

    /// <summary>The pending refit of the selected unit: the change from its loadout to the active one, or null if not on its chassis.</summary>
    public static LoadoutChange? Pending()
    {
        var unit = ActiveOutfit.Company?.SelectedUnit;
        var manager = Manager();
        var data = manager == null ? null : manager._playerLoadoutData;
        if (unit == null || data == null || data.SelectedVehicleItem == null || data.SelectedVehicleItem.UnlockGuid != unit.Chassis)
            return null;
        return LoadoutChange.Between(unit.Loadout, UnitLoadouts.Read(data));
    }

    /// <summary>A change as readable text ("fits 1x MG7; removes 2x Improvised Armor"), with item names where the game has the items.</summary>
    public static string Describe(LoadoutChange change)
    {
        var name = GameContent.Names();
        string Items(IEnumerable<GearStock> items) =>
            string.Join(", ", items.Select(item => $"{item.Count}x {name(item.Item)}"));
        var parts = new List<string>();
        if (change.Fitted.Count > 0)
            parts.Add($"fits {Items(change.Fitted)}");
        if (change.Removed.Count > 0)
            parts.Add($"removes {Items(change.Removed)}");
        return parts.Count == 0 ? "no item changes" : string.Join("; ", parts);
    }

    private static Company RunningCompany()
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        if (company.End != null)
            throw new InvalidOperationException($"The outfit has ended. {Slot.Describe(company.End)}.");
        return company;
    }

    private static PlayerLoadoutManager? Manager()
    {
        var manager = Object.FindAnyObjectByType<PlayerLoadoutManager>();
        return manager == null ? null : manager;
    }

    /// <summary>The vehicle data of the active loadout, or null without a loaded loadout manager or chassis.</summary>
    public static VehicleItemData? ActiveChassis()
    {
        var manager = Manager();
        var vehicle = manager == null || manager._playerLoadoutData == null ? null : manager._playerLoadoutData.SelectedVehicleItem;
        return vehicle == null ? null : vehicle;
    }

    // The vehicle data the unit is fitted with (UnitVehicles), or null if the game doesn't have its chassis.
    private static VehicleItemData? Vehicle(PlayerLoadoutManager manager, UnitInstance unit)
    {
        var chassis = manager._itemsData.Items.OfType<VehicleItemData>().FirstOrDefault(v => v != null && v.UnlockGuid == unit.Chassis);
        return chassis == null ? null : UnitVehicles.For(unit, chassis);
    }

    private static string DescribeLoadout()
    {
        var manager = Manager();
        var loadout = manager == null ? null : manager._playerLoadoutData;
        if (loadout == null || loadout.SelectedVehicleItem == null)
            return "none";

        var name = GameContent.Names();
        var read = UnitLoadouts.Read(loadout);
        var unit = ActiveOutfit.Company?.SelectedUnit;
        return $"{loadout.SelectedVehicleItem.ItemName} ({(unit == null ? "no unit" : $"unit {unit}")}); " +
               $"weapons [{string.Join(", ", read.Weapons.Select(w => $"{w.Mount}:{name(w.Item)}"))}]; " +
               $"modules [{string.Join(", ", read.Modules.Select(m => $"{m.Mount}.{m.Slot}:{name(m.Item)}"))}]; " +
               $"supports [{string.Join(", ", read.Supports.Select(s => $"{s.Slot}:{name(s.Item)}"))}]; " +
               $"{(ItemCopies.IsCopy(loadout.SelectedVehicleItem) ? "unit's own mounts" : "chassis mounts")} {DescribeMounts(loadout.SelectedVehicleItem)}";
    }

    private static string DescribeMounts(VehicleItemData vehicle) =>
        $"weapon [{string.Join(", ", (vehicle.WeaponMounts ?? []).Select((m, i) => $"{i}:{string.Join("/", m.AllowedSizes ?? [])} " +
                                                                                     $"{string.Join("/", (m.AllowedTypes ?? []).Where(t => t != null).Select(t => t.TypeName))}"))}] " +
        $"module [{string.Join(", ", (vehicle.ModulesMounts ?? []).Select((m, i) => $"{i}:{(m.ModuleMountType == null ? "?" : m.ModuleMountType.TypeName)} x{m.ModuleSlots}"))}]";
}
