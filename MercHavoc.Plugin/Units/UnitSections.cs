using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ManagerData;
using MercHavoc.Allies;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Damage;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Per-section damage on the outfit's units. In merc mode the player's spawned vehicle and each deployed squadmate
///     get weapon sections in the condition their unit came back in from its last mission, and every hit on a section
///     records the sections' condition on the unit, so the company saved when the mission is left holds it. Only damaged sections are kept;
///     a destroyed section keeps the items it carried for the debrief's loss rolls. The unit's section pass-through traits
///     change the share of a hit on a section that passes through to the hull (<see cref="TraitRules.PassThrough" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerLoadoutSpawned))]
internal static class UnitSections
{
    /// <summary>The self-check feature of unit section damage.</summary>
    public const string FeatureName = "Unit sections";

    private static readonly Dictionary<SectionedVehicle, (Company Company, int UnitId)> Fielded = new();
    private static ILogger _logger = null!;
    private static PlayerLoadoutData? _loadout;

    /// <summary>
    ///     The player's vehicle and loadout while it has no weapon sections (a chassis without weapon mounts keeps the
    ///     game's pooled damage), else null.
    /// </summary>
    public static (GameObject Vehicle, PlayerLoadoutData Loadout)? Unsectioned { get; private set; }

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(UnitSections)) || !SectionDamage.IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; units take the game's pooled damage only");
            return;
        }

        P_VehicleSpawner.OnPlayerLoadoutSpawned += loadout => _loadout = loadout;
        P_VehicleSpawner.OnPlayerSpawned += OnPlayerSpawned;
        SquadDeployment.SquadmateDeployed += OnSquadmateDeployed;
        SectionDamage.SectionDamaged += Record;
    }

    /// <summary>The unit's sections as the Damage library restores them.</summary>
    public static IEnumerable<SectionState> States(UnitInstance unit) =>
        unit.Sections.Select(section => new SectionState(section.Section, section.Structure, section.Armor, section.Items, section.Mounts));

    /// <summary>The unit's damaged and destroyed sections as readable text, or empty when every section is intact.</summary>
    public static string Describe(UnitInstance unit, Func<string, string> itemName) =>
        string.Join(", ", unit.Sections.Select(s => s.Destroyed
            ? $"{SectionNames.Display(s.Section)} destroyed{(s.Items.Count == 0 ? "" : $" ({string.Join(", ", s.Items.Select(itemName))})")}"
            : $"{SectionNames.Display(s.Section)} {s.Structure.ToString("0%", CultureInfo.InvariantCulture)}"));

    private static void OnPlayerSpawned(GameObject vehicle)
    {
        Unsectioned = null;
        if (!MercMode.State.IsActive)
            return;

        try
        {
            var company = ActiveOutfit.Company;
            var unit = UnitBay.ActiveUnit;
            var loadout = _loadout;
            if (company == null || unit == null || loadout == null || loadout.SelectedVehicleItem == null)
                return;
            if (loadout.SelectedVehicleItem.UnlockGuid != unit.Chassis)
            {
                _logger.Warn($"The spawned vehicle '{loadout.SelectedVehicleItem.ItemName}' isn't unit {unit}'s chassis; no weapon sections attached");
                return;
            }

            if (Field(company, unit, vehicle, loadout, VehicleRole.Player) == null)
                Unsectioned = (vehicle, loadout);
        }
        catch (Exception e)
        {
            _logger.Error("Could not attach weapon sections to the player's unit; it takes the game's pooled damage only", e);
        }
    }

    private static void OnSquadmateDeployed(UnitInstance unit, AiVehicle ally)
    {
        try
        {
            if (ActiveOutfit.Company is { } company)
                Field(company, unit, ally.gameObject, ally.Loadout, VehicleRole.Ally);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not attach weapon sections to squadmate {unit}; it takes the game's pooled damage only", e);
        }
    }

    private static SectionedVehicle? Field(Company company, UnitInstance unit, GameObject vehicle, PlayerLoadoutData loadout, VehicleRole role)
    {
        Fielded.Keys.Where(v => v == null).ToList().ForEach(v => Fielded.Remove(v));
        var sectioned = SectionDamage.Attach(vehicle, loadout, States(unit), role, share => TraitRules.PassThrough(unit.Changes.Traits, share));
        if (sectioned == null)
            return null;
        Fielded[sectioned] = (company, unit.Id);
        _logger.Info($"Unit {unit} deployed{(role == VehicleRole.Ally ? " as a squadmate" : "")} with weapon sections: {sectioned.Describe()}");
        return sectioned;
    }

    private static void Record(SectionedVehicle vehicle, WeaponSection section)
    {
        // Once a contract's mission is concluded, its units' damage is what its end screen showed.
        if (!Fielded.TryGetValue(vehicle, out var fielded) || fielded.Company != ActiveOutfit.Company || ContractRun.Concluded)
            return;

        var damaged = vehicle.Snapshot()
            .Where(state => state.Structure < 1 || state.Armor < 1)
            .Select(state => new SectionCondition(state.Section, state.Structure, state.Armor, state.Items, state.Mounts, []));
        fielded.Company.RecordSections(fielded.UnitId, damaged);
    }
}
