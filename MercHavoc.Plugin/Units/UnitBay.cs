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
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.UI.Native;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The outfit's units in the game's single active loadout, which holds one unit at a time: the
///     <see cref="ActiveUnit" />, which the vehicle builder fits and the player's vehicle spawns as. A unit is swapped in
///     when the builder opens on it (<see cref="OpenBuilder" />), when it deploys as the main unit
///     (<see cref="Load" />), and when the builder switches to its chassis. When the loadout manager starts, or the
///     active unit has left the roster, the active unit is swapped in again, or another: the main unit of the last
///     deployed squad, else the first unit; without units, the active loadout keeps its chassis with nothing fitted. What
///     the builder fitted is the active unit's pending refit (<see cref="PendingPlan" />): it is carried out only when the
///     player confirms it (<see cref="Confirm" />), and cancelling it puts the unit's own loadout back
///     (<see cref="Revert" />), as do a mission load and leaving the session. No other unit is swapped in while a refit
///     is pending. While the builder is open, its lists offer only the outfit's chassis and the items that can still be
///     fitted, and nothing to fit on a unit in work. A mission doesn't launch without an active unit, while the active
///     loadout isn't on its chassis, or while it is in work, a wreck, or has a pending refit (<see cref="DeployRefusal" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnMissionSceneLoaded))]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager.GetDefaultWeaponGroups))]
internal static class UnitBay
{
    /// <summary>The self-check feature of unit instances.</summary>
    public const string FeatureName = "Unit instances";

    private static ILogger _logger = null!;
    private static Company? _activeCompany;
    private static int? _activeId;
    private static PlayerLoadoutManager? _manager;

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
        SceneLoadManager.OnMissionSceneLoaded += RevertSafely;
        BuilderPanel.Initialize(logger);
    }

    /// <summary>
    ///     The unit in the active loadout: the one the vehicle builder fits and the player's vehicle spawns as; null before
    ///     one is swapped in for the outfit being played, or once it has left the roster.
    /// </summary>
    public static UnitInstance? ActiveUnit
    {
        get
        {
            var company = ActiveOutfit.Company;
            return company == null || company != _activeCompany || _activeId is not { } id ? null : company.Units.FirstOrDefault(u => u.Id == id);
        }
    }

    /// <summary>
    ///     Swaps the active unit into the loaded loadout manager's active loadout again, after something other than a
    ///     refit changed its loadout or the roster; does nothing without a manager or an outfit.
    /// </summary>
    public static void SwapInActive()
    {
        var manager = Manager();
        if (manager != null)
            SwapInActive(manager);
    }

    /// <summary>
    ///     Swaps the active unit, or, without one, the main unit of the last deployed squad or else the first unit, into the
    ///     active loadout; empties the active loadout on its chassis when the outfit has no units, so no lost unit's gear
    ///     stays fitted. Does nothing when no outfit is being played.
    /// </summary>
    public static void SwapInActive(PlayerLoadoutManager manager)
    {
        var company = ActiveOutfit.Company;
        var data = manager._playerLoadoutData;
        if (company == null || manager._itemsData == null || data == null)
            return;

        var unit = ActiveUnit ?? DefaultUnit(company);
        if (unit == null)
        {
            _activeId = null;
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

        MakeActive(company, unit);
        UnitLoadouts.Apply(manager, vehicle, unit.Loadout);
    }

    /// <summary>
    ///     Swaps the unit <paramref name="unitId" /> into the active loadout. An open vehicle builder switches to it as if
    ///     its chassis card had been picked.
    /// </summary>
    /// <exception cref="InvalidOperationException">No running outfit, no such unit, or the active unit has a pending refit.</exception>
    public static UnitInstance Load(int unitId)
    {
        var company = RunningCompany();
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId) ?? throw new InvalidOperationException($"The outfit has no unit #{unitId}.");
        if (PendingRefusal() is { } pending)
            throw new InvalidOperationException(pending);
        MakeActive(company, unit);
        SwapInAndShow();
        return unit;
    }

    /// <summary>
    ///     Swaps in another unit once the active unit has left the roster (sold, lost) or when none was active, as after
    ///     buying, selling, assembling or adding a unit. An open vehicle builder follows. A failure is logged, not thrown,
    ///     as the change itself has happened.
    /// </summary>
    public static void FollowRoster()
    {
        if (ActiveOutfit.Company == null || ActiveUnit != null)
            return;

        try
        {
            SwapInAndShow();
        }
        catch (Exception e)
        {
            _logger.Error("Could not swap another unit into the active loadout", e);
        }
    }

    private static void SwapInAndShow()
    {
        var manager = Manager();
        if (manager == null)
            return;

        SwapInActive(manager);
        if (manager._playerLoadoutData != null && manager._playerLoadoutData.SelectedVehicleItem != null)
            BuilderPanel.ShowVehicle(manager._playerLoadoutData.SelectedVehicleItem);
    }

    /// <summary>
    ///     Opens the vehicle builder on the unit <paramref name="unitId" />, without a mission to launch: the unit is swapped
    ///     in, unless it is the active unit on its own vehicle data already. For a unit in work the builder's lists offer
    ///     nothing to fit.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     No running outfit, no such unit, not in the main game menu, or another unit has a pending refit.
    /// </exception>
    public static void OpenBuilder(int unitId)
    {
        var company = RunningCompany();
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId) ?? throw new InvalidOperationException($"The outfit has no unit #{unitId}.");
        if (!SessionFlow.InHub)
            throw new InvalidOperationException("The vehicle builder only opens in the main game menu.");
        var manager = Manager();
        if (ActiveUnit != unit)
            Load(unit.Id);
        else if (manager != null && ActiveChassis() is { } active && active != Vehicle(manager, unit))
            SwapInAndShow();
        BuilderPanel.Open();
        _logger.Info($"Opened the vehicle builder on unit {unit}");
    }

    /// <summary>
    ///     Prepares the vehicle builder's switch to <paramref name="vehicle" />: makes the outfit's unit of that chassis the
    ///     active one (the active unit if it has it), and stages its loadout on its vehicle data
    ///     (<see cref="UnitVehicles" />). Returns the vehicle data to switch to, or null if the switch must not happen: the
    ///     outfit has no unit of that chassis, or the active unit has a pending refit, for which <paramref name="ask" /> is
    ///     called, so the player confirms or cancels it first.
    /// </summary>
    public static VehicleItemData? SwitchToChassis(VehicleItemData vehicle, Action ask)
    {
        var company = ActiveOutfit.Company;
        var manager = Manager();
        if (company == null || manager == null || vehicle == null)
            return vehicle;

        if (PendingPlan() is { IsEmpty: false })
        {
            _logger.Info("Chassis switch held back: the active unit has a pending refit");
            ask();
            return null;
        }

        var unit = ActiveUnit is { } active && active.Chassis == vehicle.UnlockGuid
            ? active
            : company.Units.FirstOrDefault(u => u.Chassis == vehicle.UnlockGuid);
        if (unit == null)
        {
            _logger.Warn($"The outfit has no unit with chassis '{vehicle.ItemName}'; keeping the active unit");
            return null;
        }

        MakeActive(company, unit);
        var unitVehicle = Vehicle(manager, unit) ?? vehicle;
        UnitLoadouts.Stage(manager, unitVehicle, unit.Loadout);
        return unitVehicle;
    }

    private static void MakeActive(Company company, UnitInstance unit)
    {
        _activeCompany = company;
        _activeId = unit.Id;
    }

    // The unit swapped in when none is active: the last deployed squad's main unit, else the first unit.
    private static UnitInstance? DefaultUnit(Company company)
    {
        var main = OutfitSquad.Remembered.Main;
        return company.Units.FirstOrDefault(u => u.Id == main) ?? company.Units.FirstOrDefault();
    }

    /// <summary>
    ///     Carries out the active unit's pending refit: refits it with what is fitted in the active loadout, if that
    ///     loadout is on the unit's chassis, saving the company if its loadout changed (<see cref="ActiveOutfit.Refit" />).
    ///     Returns why the refit was refused, for the player, or null if it was carried out or there was nothing to refit.
    ///     A refused refit changes nothing; the active loadout keeps what the builder fitted.
    /// </summary>
    public static string? Confirm()
    {
        var company = ActiveOutfit.Company;
        var unit = ActiveUnit;
        var data = LoadoutOf(unit, Manager());
        if (company == null || company.HasEnded || unit == null || data == null)
            return null;

        var outcome = ActiveOutfit.Refit(unit.Id, UnitLoadouts.Read(data));
        if (!outcome.Succeeded)
        {
            var refusal = RefusalMessage(company, outcome);
            _logger.Warn($"Refit of unit {unit} refused: {refusal}");
            return refusal;
        }

        _logger.Info($"Refitted unit {unit}: {Describe(outcome.Change)}; {outcome.Cost} Scrip" +
                     (outcome.Job == null ? "" : $", in work until day {outcome.Job.Completes.Day}"));
        return null;
    }

    /// <summary>
    ///     Cancels the active unit's pending refit: swaps the unit's own loadout back into the active loadout, and an open
    ///     vehicle builder shows it. Does nothing without a pending refit.
    /// </summary>
    public static void Revert()
    {
        if (PendingPlan() is not { IsEmpty: false })
            return;

        _logger.Info($"Cancelled the pending refit of unit {ActiveUnit}");
        SwapInAndShow();
    }

    /// <summary>Like <see cref="Revert" />, but logs a failure instead of throwing it.</summary>
    public static void RevertSafely()
    {
        try
        {
            Revert();
        }
        catch (Exception e)
        {
            _logger.Error("Could not put the active unit's loadout back", e);
        }
    }

    /// <summary>
    ///     Why a mission can't launch now, for the player, or null if it can: no unit is in the active loadout, the active
    ///     unit is in work or a wreck, the active loadout isn't on its chassis, or the active loadout holds a refit of it
    ///     that would put it in work.
    /// </summary>
    public static string? DeployRefusal()
    {
        var company = ActiveOutfit.Company;
        if (company == null || company.HasEnded)
            return null;
        if (company.Units.Count == 0)
            return "No units to deploy.";
        var unit = ActiveUnit;
        if (unit == null)
            return "No unit in the active loadout; choose the squad again.";

        var state = company.StateOf(unit);
        if (state.Readiness == UnitReadiness.InWork)
            return $"{unit.Name} is in work until {MercText.Day(state.Job!.Completes)}.";
        if (state.Readiness == UnitReadiness.Wreck)
            return $"{unit.Name} is a wreck.";
        if (ActiveChassis() is { } active && active.UnlockGuid != unit.Chassis)
            return $"The active loadout is on a {GameItems.DisplayName(active)}, not {unit.Name}'s {GameContent.Names()(unit.Chassis)}; choose the squad again.";
        return PendingRefusal();
    }

    /// <summary>
    ///     Why another unit can't be swapped in, or a squad deploy, while the active unit has a pending refit, or null:
    ///     the refit is confirmed or discarded first.
    /// </summary>
    public static string? PendingRefusal() =>
        ActiveUnit is { } unit && PendingPlan() is { IsEmpty: false } ? $"{unit.Name} has a pending refit; confirm or discard it." : null;

    private static string RefusalMessage(Company company, RefitOutcome outcome) => outcome.Refusal switch
    {
        RefitRefusal.UnitInWork =>
            $"{outcome.Unit.Name} is in work until {MercText.Day(company.Timeline.JobOf(outcome.Unit.Id)!.Completes)}.",
        RefitRefusal.StockShortfall =>
            $"Not in stock: {string.Join(", ", outcome.Shortfall.Select(item => Formats.Counted(GameContent.Names()(item.Item), item.Count)))}.",
        RefitRefusal.InsufficientFunds =>
            $"Refit costs {MercText.Scrip(outcome.Cost)}; funds {MercText.Scrip(company.Funds)}.",
        RefitRefusal.BaysBusy => MercText.BerthsTaken(company),
        RefitRefusal.LockedItems =>
            $"Locked: {string.Join(", ", outcome.Unit.Changes.Locked.Items.Distinct().Select(GameContent.Names()))}.",
        RefitRefusal.RemovedMount => "No weapon on a removed mount.",
        _ => $"The refit of {outcome.Unit.Name} was refused."
    };

    /// <summary>
    ///     The test for what the vehicle builder's lists offer while an outfit is played: chassis the outfit has a unit
    ///     of, and equipment (but support items) and modules the active unit can still be fitted with. Null when not filtering.
    /// </summary>
    public static Func<ItemData, bool>? Offers()
    {
        var company = ActiveOutfit.Company;
        var available = Available();
        if (company == null || available == null)
            return null;

        var unit = ActiveUnit;
        var inWork = unit != null && company.StateOf(unit).Readiness == UnitReadiness.InWork;
        var isSupport = GameContent.IsSupport();
        return item => item.Category switch
        {
            ItemData.ItemCategory.Vehicle => company.Units.Any(u => u.Chassis == item.UnlockGuid),
            ItemData.ItemCategory.Equipment or ItemData.ItemCategory.Module => !inWork && available(item.UnlockGuid) > 0 && !isSupport(item),
            _ => true
        };
    }

    /// <summary>
    ///     How many of an item, by identifier, are left to fit on the active unit: the stock plus what its saved
    ///     loadout holds, minus what the active loadout holds. The stock alone while the active loadout isn't on the
    ///     unit's chassis. Null when no outfit is being played.
    /// </summary>
    public static Func<string, int>? Available()
    {
        var company = ActiveOutfit.Company;
        if (company == null)
            return null;

        var unit = ActiveUnit;
        var manager = Manager();
        var data = manager == null ? null : manager._playerLoadoutData;
        var fitting = unit != null && data != null && data.SelectedVehicleItem != null && data.SelectedVehicleItem.UnlockGuid == unit.Chassis
            ? UnitLoadouts.Read(data)
            : null;
        return item => unit != null && fitting != null ? company.Available(unit.Id, fitting, item) : company.Stock.Count(item);
    }

    /// <summary>
    ///     The pending refit of the active unit: the change from its loadout to the active one at the refit rates, or null
    ///     without an active unit, while the active loadout isn't on its chassis, or without the rates.
    /// </summary>
    public static RefitPlan? PendingPlan()
    {
        var unit = ActiveUnit;
        var manager = Manager();
        var data = LoadoutOf(unit, manager);
        if (unit == null || data == null || manager == null || EconomyRates.Refit is not { } rates)
            return null;
        var defaults = manager.GetDefaultWeaponGroups(data.SelectedVehicleItem)
            .Select(group => new WeaponGroup(group.SalvoFire, (group.Weapons ?? []).ToList()))
            .ToList();
        return RefitPlan.For(unit, UnitLoadouts.Read(data), rates, defaults);
    }

    // The active loadout of manager if it is on the chassis of unit, else null.
    private static PlayerLoadoutData? LoadoutOf(UnitInstance? unit, PlayerLoadoutManager? manager)
    {
        var data = manager == null ? null : manager._playerLoadoutData;
        return unit == null || data == null || data.SelectedVehicleItem == null || data.SelectedVehicleItem.UnlockGuid != unit.Chassis ? null : data;
    }

    /// <summary>A change as readable text ("fits MG7; removes Improvised Armor ×2"), with item names where the game has the items.</summary>
    public static string Describe(LoadoutChange change)
    {
        var name = GameContent.Names();
        string Items(IEnumerable<GearStock> items) =>
            string.Join(", ", items.Select(item => Formats.Counted(name(item.Item), item.Count)));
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

    // The loaded loadout manager, looked up again once the one found last is destroyed or inactive.
    private static PlayerLoadoutManager? Manager()
    {
        if (_manager == null || !_manager.isActiveAndEnabled)
            _manager = Object.FindAnyObjectByType<PlayerLoadoutManager>();
        return _manager == null ? null : _manager;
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
        var unit = ActiveUnit;
        return $"{loadout.SelectedVehicleItem.ItemName} ({(unit == null ? "no unit" : $"unit {unit}")}); " +
               $"weapons [{string.Join(", ", read.Weapons.Select(w => $"{w.Mount}:{name(w.Item)}"))}]; " +
               $"modules [{string.Join(", ", read.Modules.Select(m => $"{m.Mount}.{m.Slot}:{name(m.Item)}"))}]; " +
               $"{(ItemCopies.IsCopy(loadout.SelectedVehicleItem) ? "unit's own mounts" : "chassis mounts")} {DescribeMounts(loadout.SelectedVehicleItem)}";
    }

    private static string DescribeMounts(VehicleItemData vehicle) =>
        $"weapon [{string.Join(", ", (vehicle.WeaponMounts ?? []).Select((m, i) => $"{i}:{string.Join("/", m.AllowedSizes ?? [])} " +
                                                                                     $"{string.Join("/", (m.AllowedTypes ?? []).Where(t => t != null).Select(t => t.TypeName))}"))}] " +
        $"module [{string.Join(", ", (vehicle.ModulesMounts ?? []).Select((m, i) => $"{i}:{(m.ModuleMountType == null ? "?" : m.ModuleMountType.TypeName)} x{m.ModuleSlots}"))}]";
}
