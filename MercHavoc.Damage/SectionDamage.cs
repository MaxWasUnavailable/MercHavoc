using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using Helper;
using ManagerData;
using MercHavoc.Common.Commands;
using ILogger = MercHavoc.Common.Logging.ILogger;
using MercHavoc.Common.Requirements;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Patches;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Damage;

/// <summary>Who drives a vehicle with sections.</summary>
public enum VehicleRole
{
    /// <summary>The player: the HUD's paper doll and weapon rows follow this vehicle.</summary>
    Player,

    /// <summary>An AI-driven vehicle on the player's side; it has no HUD.</summary>
    Ally
}

/// <summary>
///     Per-section damage for player-type vehicles. <see cref="Attach" /> gives a spawned vehicle its weapon sections:
///     the chassis's sections from the section map, or one per weapon-carrying arm if the chassis isn't mapped. The
///     vehicle's pooled shield takes every hit first; of what passes it, a section with its own hitbox takes most of each
///     hit on it and passes the rest through to the vehicle's pooled health, and a section inside the hull outline takes
///     its share of the hull's hits, which the pooled health takes in
///     full. The vehicle still dies through the game's health flow. A destroyed section takes the weapons on its mounts
///     offline and records which items they were. Section state is read with <see cref="SectionedVehicle.Snapshot" />
///     and restored by passing it to <see cref="Attach" />.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._healthHandler))]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._canTakeCollisionDamage))]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._unitComponent))]
[RequiresMember(typeof(HitHandler), nameof(HitHandler.OnDamagedType))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._structureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._armorValue))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentStructureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentArmorValue))]
[RequiresMember(typeof(P_WeaponSpawner), nameof(P_WeaponSpawner._weaponMountId))]
[RequiresMember(typeof(HudWeaponGroupRowHandler), nameof(HudWeaponGroupRowHandler._weaponId))]
[RequiresMember(typeof(HudWeaponGroupRowHandler), nameof(HudWeaponGroupRowHandler._currentAmmo))]
[RequiresMember(typeof(HudWeaponGroupRowHandler), nameof(HudWeaponGroupRowHandler._ammoText))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentShield))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxShield))]
[RequiresMember(typeof(ModifierHelperClass), nameof(ModifierHelperClass.CalculateMaxHealth))]
[RequiresMember(typeof(ModifierHelperClass), nameof(ModifierHelperClass.CalculateMaxArmor))]
public static class SectionDamage
{
    /// <summary>The self-check feature of weapon sections.</summary>
    public const string FeatureName = "Weapon sections";

    private static readonly List<SectionedVehicle> Live = [];
    private static ILogger _logger = null!;
    private static bool _hitSplitApplied;

    /// <summary>
    ///     True if the self-check left the feature enabled and the hitbox hit split is patched in; <see cref="Attach" />
    ///     attaches nothing otherwise.
    /// </summary>
    public static bool IsAvailable => _hitSplitApplied && Features.IsEnabled(typeof(SectionDamage));

    /// <summary>The vehicles with sections in the current scene.</summary>
    public static IReadOnlyList<SectionedVehicle> Vehicles
    {
        get
        {
            Live.RemoveAll(vehicle => vehicle == null);
            return Live;
        }
    }

    /// <summary>The player's vehicle with sections, or null.</summary>
    public static SectionedVehicle? Player => Vehicles.LastOrDefault(vehicle => vehicle.Role == VehicleRole.Player);

    /// <summary>True while the HUD paper doll is hidden, such as under a screen that covers the mission.</summary>
    public static bool PaperDollHidden { get; set; }

    /// <summary>Raised after sections are attached to a vehicle.</summary>
    public static event Action<SectionedVehicle>? Attached;

    /// <summary>Raised after a hit damaged a section, including the hit that destroyed it.</summary>
    public static event Action<SectionedVehicle, WeaponSection>? SectionDamaged;

    /// <summary>Raised when a section is destroyed in play, after its weapons went offline; not for sections restored as destroyed.</summary>
    public static event Action<SectionedVehicle, WeaponSection>? SectionDestroyed;

    internal static ILogger Logger => _logger;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        _hitSplitApplied = SectionHitboxPatch.IsApplied;
        if (!IsAvailable)
        {
            logger.Warn(Features.IsEnabled(typeof(SectionDamage))
                ? $"Feature '{FeatureName}' is off: the section hit split patch is not applied; vehicles keep the game's damage"
                : $"Feature '{FeatureName}' is disabled; vehicles keep the game's damage");
            return;
        }

        DebugState.Register("sections", () => Player is { } player ? player.Describe() : "none");
    }

    /// <summary>
    ///     Attaches weapon sections to a spawned <paramref name="vehicle" /> (the object holding its rigidbody, as
    ///     <c>P_VehicleSpawner.OnPlayerSpawned</c> passes it) fitted with <paramref name="loadout" />, after its weapons
    ///     were loaded. Sections are sized from the loadout's maximum health and armor and start in the condition
    ///     <paramref name="state" /> gives for them, intact otherwise. <paramref name="passThrough" />, if given, maps each
    ///     section's pass-through share to the one the vehicle uses. Returns null, leaving the vehicle's damage as it is,
    ///     if the feature is disabled or the vehicle has no pooled health or no sections; returns the existing sections if
    ///     the vehicle has them already.
    /// </summary>
    public static SectionedVehicle? Attach(GameObject vehicle, PlayerLoadoutData loadout, IEnumerable<SectionState> state, VehicleRole role,
        Func<double, double>? passThrough = null)
    {
        if (!IsAvailable || vehicle == null || loadout == null || loadout.SelectedVehicleItem == null)
            return null;

        var existing = vehicle.GetComponent<SectionedVehicle>();
        if (existing != null)
        {
            _logger.Warn($"'{vehicle.name}' already has weapon sections");
            return existing;
        }

        var hitHandlers = vehicle.GetComponentsInChildren<HitHandler>();
        var pooled = hitHandlers.Select(h => h._healthHandler).FirstOrDefault(h => h != null);
        if (pooled == null)
        {
            _logger.Warn($"'{vehicle.name}' has no pooled health handler; no weapon sections attached");
            return null;
        }

        var chassis = loadout.SelectedVehicleItem.UnlockGuid;
        var paths = vehicle.GetComponentsInChildren<Transform>().ToDictionary(t => t, t => PathOf(t, vehicle.transform));
        var mapped = SectionMaps.Map.For(chassis);
        var definitions = mapped ?? ArmDiscovery.Discover(vehicle.GetComponentsInChildren<P_WeaponSpawner>().Select(s => paths[s.transform]), SectionMaps.Map.PassThrough);
        if (passThrough != null)
            definitions = definitions.Select(d => d with { PassThrough = passThrough(d.PassThrough) }).ToList();
        var plan = SectionPlan.Build(definitions, ModifierHelperClass.CalculateMaxHealth(loadout), ModifierHelperClass.CalculateMaxArmor(loadout), state);
        foreach (var unmatched in plan.Unmatched)
            _logger.Warn($"'{loadout.SelectedVehicleItem.ItemName}' has no section '{unmatched.Section}'; its stored state is ignored");

        var sectioned = vehicle.AddComponent<SectionedVehicle>();
        // The hull is every hit handler on the pooled path; a vanilla plate routed to its own UnitComponent is not.
        sectioned.Initialize(role, chassis, loadout, pooled, hitHandlers.Where(h => h._healthHandler == pooled && h._unitComponent == null).ToList());
        foreach (var planned in plan.Sections)
        {
            var roots = paths.Where(p => TransformPath.EndsWith(p.Value, planned.Definition.Root)).Select(p => p.Key).ToList();
            if (roots.Count != 1)
            {
                _logger.Warn($"Section '{planned.Definition.Name}' of '{loadout.SelectedVehicleItem.ItemName}': {roots.Count} transforms match " +
                             $"'{planned.Definition.Root}'; the section is left out");
                continue;
            }

            sectioned.Add(planned, roots[0]);
        }

        if (sectioned.Sections.Count == 0)
        {
            _logger.Warn($"'{loadout.SelectedVehicleItem.ItemName}' has no weapon sections; it keeps the game's damage");
            UnityEngine.Object.Destroy(sectioned);
            return null;
        }

        Live.Add(sectioned);
        _logger.Info($"Attached {sectioned.Sections.Count} weapon section(s) to '{loadout.SelectedVehicleItem.ItemName}' as {role} " +
                     $"({(mapped == null ? "arm discovery" : "section map")}): {sectioned.Describe()}");
        Attached?.Invoke(sectioned);
        return sectioned;
    }

    /// <summary>The vehicle with sections whose pooled health is <paramref name="pooled" />, or null.</summary>
    internal static SectionedVehicle? Of(HealthHandler pooled)
    {
        foreach (var vehicle in Live)
            if (vehicle != null && vehicle.Pooled == pooled)
                return vehicle;
        return null;
    }

    internal static void RaiseDamaged(SectionedVehicle vehicle, WeaponSection section) => Raise(SectionDamaged, vehicle, section);

    internal static void RaiseDestroyed(SectionedVehicle vehicle, WeaponSection section) => Raise(SectionDestroyed, vehicle, section);

    // Listener exceptions are logged here so they never reach the game's hit handling.
    private static void Raise(Action<SectionedVehicle, WeaponSection>? handlers, SectionedVehicle vehicle, WeaponSection section)
    {
        if (handlers == null)
            return;
        foreach (var handler in handlers.GetInvocationList().Cast<Action<SectionedVehicle, WeaponSection>>())
            try
            {
                handler(vehicle, section);
            }
            catch (Exception e)
            {
                _logger.Error($"A listener failed on section '{section.SectionName}'", e);
            }
    }

    /// <summary>The path of <paramref name="transform" /> below <paramref name="root" />; empty for the root itself.</summary>
    internal static string PathOf(Transform transform, Transform root)
    {
        var names = new List<string>();
        for (var t = transform; t != null && t != root; t = t.parent)
            names.Add(t.name);
        names.Reverse();
        return string.Join(TransformPath.Separator.ToString(), names);
    }
}
