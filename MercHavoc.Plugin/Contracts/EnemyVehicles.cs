using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using FunkyCode;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Items;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Damage;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UI.TacRadar;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Gives the enemy-side AI vehicles (<see cref="AiVehicles" /> on <see cref="UnitSide.Enemy" />) what a HIVE unit has,
///     registering each as it spawns (<see cref="AiVehicles.Spawned" />, an <see cref="EnemyVehicle" /> on its root):
///     <list type="bullet">
///         <item>
///             a radar dot: a <see cref="TacRadarMarker" /> on its body with the <see cref="TacRadarMarkerData" /> most of
///             the loaded HIVE unit group prefabs (<see cref="UnitGroupData.Prefab" />) carry;
///         </item>
///         <item>
///             an <see cref="EliminationScoringHandler" /> on its root with its <see cref="EnemyVehicleScore" /> and
///             <c>_callOnDisable</c> off, so only its death scores, not its removal;
///         </item>
///         <item>its kill name: its variant's name when spawned from one (<see cref="Spawn" />), else its chassis's.</item>
///     </list>
///     At its death (<see cref="AiVehicles.Destroyed" />, raised from its health's <see cref="HealthHandler.OnDeath" />) the
///     radar marker and the lights that were on go off, the kill feed shows "[name] Destroyed" as for a core
///     (<see cref="HudCombatLogHandler.HandleCoreDestroyed" />), and the running contract counts the kill
///     (<see cref="ContractRun.RecordKill" />) with its wreck (<see cref="Wreck" />), which its salvage is rolled from, and
///     the game gets the elimination score
///     (<see cref="EliminationScoringHandler.Score()" />), which elimination objectives and the AI command's threat level add
///     up; while the contract's force has targets, <see cref="Patches.EliminationTargetPatch" /> leaves the score out of
///     elimination objectives, as for a HIVE unit.
/// </summary>
/// <remarks>
///     The vehicles count as living enemy units (<see cref="EnemyUnits" />, so the Exit rule and the force) from
///     <see cref="AiVehicles" /> itself, so a vehicle this adapter failed to register, or every vehicle while its feature
///     is disabled, still counts as an enemy alive.
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(HudCombatLogHandler), nameof(HudCombatLogHandler.HandleCoreDestroyed))]
[RequiresMember(typeof(EliminationScoringHandler), nameof(EliminationScoringHandler._callOnDisable))]
[RequiresMember(typeof(EliminationScoringHandler), nameof(EliminationScoringHandler._scoreAmount))]
internal static class EnemyVehicles
{
    /// <summary>The self-check feature of the enemy vehicles' adapter.</summary>
    public const string FeatureName = "Enemy vehicles";

    private static ILogger _logger = null!;
    private static TacRadarMarkerData? _markerData;
    private static bool _markerWarned;

    // The variant being spawned by Spawn, which AiVehicles.Spawned registers within that call.
    private static Variant? _spawning;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(EnemyVehicles)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; enemy-side vehicles count as enemies alive but get no radar dot, kill feed line, " +
                        "contract kill or elimination score");
            return;
        }

        AiVehicles.Spawned += OnSpawned;
        AiVehicles.Destroyed += OnDestroyed;
        DebugState.Register("enemy-vehicles", Describe);
        DebugState.Register("enemy-traits", DescribeTraits);
    }

    /// <summary>
    ///     Spawns <paramref name="variant" /> on the enemy side at <paramref name="position" />, under AI; its kill
    ///     name is the variant's name. It is built as a unit of the variant is: on
    ///     the vehicle data with the variant's mounts and traits (<see cref="UnitVehicles" />), a copy apart from the shared
    ///     chassis, with its speed traits applied (<see cref="UnitSpeed" />). The damage it deals is multiplied by
    ///     <paramref name="damage" /> (<see cref="AiVehicle.ScaleDamage" />, the fielding faction's
    ///     <see cref="Faction.VehicleDamage" />); when that fails it keeps its full damage, with a warning. It fights at
    ///     <paramref name="distance" /> (the fielding faction's <see cref="Faction.FightingDistanceOf" />) as far as its weapons
    ///     allow (<see cref="FightingBehaviour" />). A vehicle whose speed traits fail is removed before the exception propagates.
    /// </summary>
    /// <exception cref="InvalidOperationException">AI vehicles are unavailable, or the game lacks the variant's chassis.</exception>
    public static AiVehicle Spawn(Variant variant, Vector2 position, double damage, double distance)
    {
        var chassis = Chassis(variant);
        var items = GameItems.Load();
        var loadout = UnitLoadouts.Build(UnitVehicles.For(variant, chassis), variant.Loadout, items.All);
        loadout.name = $"MercHavoc enemy {variant.Name}";
        _spawning = variant;
        try
        {
            var vehicle = AiVehicles.Spawn(loadout, position, UnitSide.Enemy, null, $"MercHavoc enemy {variant.Name} ({chassis.ItemName})",
                new FightingBehaviour(distance));
            try
            {
                UnitSpeed.Apply(vehicle.gameObject, variant.Changes.Traits, $"Enemy {variant.Name}");
            }
            catch
            {
                Object.Destroy(vehicle.gameObject);
                throw;
            }

            ScaleDamage(vehicle, damage);
            return vehicle;
        }
        finally
        {
            _spawning = null;
        }
    }

    private static void ScaleDamage(AiVehicle vehicle, double factor)
    {
        try
        {
            _logger.Info($"Enemy vehicle {vehicle.name}: damage x{factor:0.###} on {vehicle.ScaleDamage(factor)}");
        }
        catch (InvalidOperationException e)
        {
            _logger.Warn($"Enemy vehicle {vehicle.name} keeps its full damage: {e.Message}");
        }
    }

    /// <summary>The game's chassis of <paramref name="variant" />.</summary>
    /// <exception cref="InvalidOperationException">The game lacks the chassis or its prefab.</exception>
    public static VehicleItemData Chassis(Variant variant) =>
        FindChassis(variant) ?? throw new InvalidOperationException($"Variant '{variant.Id}': the game has no chassis '{variant.Chassis}'");

    /// <summary>True when <see cref="Spawn" /> can spawn <paramref name="variant" />: AI vehicles are available and the game has its chassis with a prefab.</summary>
    public static bool CanSpawn(Variant variant) => AiVehicles.IsAvailable && FindChassis(variant) != null;

    private static VehicleItemData? FindChassis(Variant variant) =>
        GameItems.Load().Find(variant.Chassis) is VehicleItemData chassis && chassis.ItemPrefab != null ? chassis : null;

    /// <summary>
    ///     The name <paramref name="vehicle" />'s kill is shown by: its variant's name when spawned from one, else its
    ///     chassis's.
    /// </summary>
    public static string NameOf(AiVehicle vehicle)
    {
        var mark = vehicle.GetComponent<EnemyVehicle>();
        return mark != null ? mark.Name : ChassisName(vehicle);
    }

    private static string ChassisName(AiVehicle vehicle) =>
        vehicle.Loadout != null && vehicle.Loadout.SelectedVehicleItem != null ? vehicle.Loadout.SelectedVehicleItem.ItemName : vehicle.name;

    private static void OnSpawned(AiVehicle vehicle)
    {
        if (vehicle.Side != UnitSide.Enemy)
            return;

        var mark = vehicle.gameObject.AddComponent<EnemyVehicle>();
        mark.Name = _spawning?.Name ?? ChassisName(vehicle);
        mark.Variant = _spawning;
        mark.Lights = vehicle.GetComponentsInChildren<Light2D>().Cast<Behaviour>()
            .Concat(vehicle.GetComponentsInChildren<LightSprite2D>())
            .Where(l => l.enabled)
            .ToList();

        var status = vehicle.Status;
        var scoring = vehicle.gameObject.AddComponent<EliminationScoringHandler>();
        scoring._callOnDisable = false;
        scoring._scoreAmount = EnemyVehicleScore.Of(status.MaxHealth, status.MaxArmor);
        mark.Scoring = scoring;
        mark.Marker = AddMarker(vehicle);
        _logger.Info($"Enemy vehicle {vehicle.name}: kill name '{mark.Name}', elimination score {scoring._scoreAmount}, " +
                     $"radar marker {(mark.Marker == null ? "none" : $"'{_markerData!.name}'")}, {mark.Lights.Count} light(s)");
    }

    private static void OnDestroyed(AiVehicle vehicle)
    {
        if (vehicle.Side != UnitSide.Enemy)
            return;

        var mark = vehicle.GetComponent<EnemyVehicle>();
        var name = NameOf(vehicle);
        Step(vehicle, "switch off its radar marker and lights", () =>
        {
            if (mark == null)
                return;
            if (mark.Marker != null)
                Object.Destroy(mark.Marker);
            foreach (var light in mark.Lights.Where(l => l != null))
                light.enabled = false;
        });
        Step(vehicle, "show it in the kill feed", () =>
        {
            foreach (var feed in Object.FindObjectsByType<HudCombatLogHandler>(FindObjectsSortMode.None).Where(f => f.isActiveAndEnabled))
                feed.HandleCoreDestroyed(name);
        });
        Step(vehicle, "count the kill", () => ContractRun.RecordKill(new VehicleKill(name, Wreck(vehicle))));
        Step(vehicle, "score the elimination", () =>
        {
            if (mark == null || mark.Scoring == null)
                throw new InvalidOperationException("it was not registered");
            mark.Scoring.Score();
        });
    }

    /// <summary>
    ///     What is left of the destroyed <paramref name="vehicle" />: its chassis, the loadout it fought with, with
    ///     weapon sections attached their condition, and the variant it was spawned as (<see cref="Spawn" />). Null, with an error logged, when the vehicle can't be read, so its
    ///     kill leaves no salvage.
    /// </summary>
    public static VehicleWreck? Wreck(AiVehicle vehicle)
    {
        try
        {
            var loadout = vehicle.Loadout;
            if (loadout == null || loadout.SelectedVehicleItem == null)
                throw new InvalidOperationException("it has no loadout");

            var sectioned = vehicle.GetComponent<SectionedVehicle>();
            IReadOnlyList<SectionCondition> sections = sectioned == null
                ? []
                : sectioned.Snapshot().Select(s => new SectionCondition(s.Section, s.Structure, s.Armor, s.Items, s.Mounts, [])).ToList();
            var mark = vehicle.GetComponent<EnemyVehicle>();
            var variant = mark == null ? null : mark.Variant;
            var wreck = new VehicleWreck(loadout.SelectedVehicleItem.UnlockGuid, UnitLoadouts.Read(loadout), sections, variant?.Id);
            _logger.Info($"Enemy vehicle {vehicle.name} wrecked: chassis {loadout.SelectedVehicleItem.ItemName}, " +
                         $"variant {variant?.Id ?? "none"}, salvageable items " +
                         $"[{string.Join(", ", wreck.Items)}], {sections.Count(s => s.Destroyed)} of {sections.Count} section(s) destroyed");
            return wreck;
        }
        catch (Exception e)
        {
            _logger.Error($"Enemy vehicle {vehicle.name} destroyed: could not read its wreck; its kill leaves no salvage", e);
            return null;
        }
    }

    private static void Step(AiVehicle vehicle, string what, Action step)
    {
        try
        {
            step();
        }
        catch (Exception e)
        {
            _logger.Error($"Enemy vehicle {vehicle.name} destroyed: could not {what}", e);
        }
    }

    // A radar marker on the vehicle's body, which moves apart from its root; null without HIVE marker data.
    private static GameObject? AddMarker(AiVehicle vehicle)
    {
        var data = MarkerData();
        if (data == null)
        {
            if (!_markerWarned)
                _logger.Warn("No loaded HIVE unit group carries a radar marker; enemy vehicles get no radar dot");
            _markerWarned = true;
            return null;
        }

        var body = vehicle.GetComponentInChildren<Rigidbody2D>();
        var marker = new GameObject("MercHavoc enemy radar marker");
        marker.transform.SetParent(body == null ? vehicle.transform : body.transform, false);
        marker.AddComponent<TacRadarMarker>().MarkerData = data;
        return marker;
    }

    // The marker data most HIVE unit group prefabs carry.
    private static TacRadarMarkerData? MarkerData()
    {
        if (_markerData != null)
            return _markerData;
        _markerData = Resources.FindObjectsOfTypeAll<UnitGroupData>()
            .Where(g => g != null && g.Prefab != null)
            .SelectMany(g => g.Prefab.GetComponentsInChildren<TacRadarMarker>(true))
            .Select(m => m.MarkerData)
            .Where(d => d != null)
            .GroupBy(d => d)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .FirstOrDefault();
        if (_markerData != null)
            _logger.Info($"Enemy vehicles take the radar marker '{_markerData.name}' (colour {_markerData.MarkerColor}, size {_markerData.Size})");
        return _markerData;
    }

    // "[8] 'Badger G-2 "Rivet Gun"' [patchwork-frame, common-parts] on 'V - Badger (MercHavoc badger-g2)' | health 355
    // armor 0 shield 0 | engine force 220 | vehicle modifiers [...]" per enemy variant.
    private static string DescribeTraits()
    {
        var lines = AiVehicles.OnSide(UnitSide.Enemy)
            .Select(v => (Vehicle: v, Mark: v.GetComponent<EnemyVehicle>()))
            .Where(v => v.Mark != null && v.Mark.Variant != null)
            .Select(v =>
            {
                var status = v.Vehicle.Status;
                var data = v.Vehicle.Loadout == null ? null : v.Vehicle.Loadout.SelectedVehicleItem;
                var modifiers = data == null ? null : data.VehicleModifiers;
                var described = (modifiers ?? []).Select(m => $"{m.ModifierType} {m.ModifierAmount:0.###}");
                return $"[{v.Vehicle.Index}] '{v.Mark.Name}' [{string.Join(", ", v.Mark.Variant!.Changes.Traits.Select(t => t.Id))}] " +
                       $"on '{(data == null ? "none" : data.name)}' | health {status.MaxHealth:0.#} armor {status.MaxArmor:0.#} shield {status.MaxShield:0.#} | " +
                       $"engine force {UnitSpeed.EngineForce(v.Vehicle.gameObject)?.ToString("0.#") ?? "?"} | vehicle modifiers [{string.Join(", ", described)}]";
            })
            .ToList();
        return lines.Count == 0 ? "none" : string.Join("; ", lines);
    }

    // "[8] 'Badger G-2 "Rivet Gun"' alive, score 2, marker on, fits item:hmg-long-belt, AC-20, Improvised Armor" per enemy
    // vehicle, an item variant by its key.
    private static string Describe()
    {
        var vehicles = AiVehicles.OnSide(UnitSide.Enemy).ToList();
        if (vehicles.Count == 0)
            return "none";
        var names = GameItems.Load();
        return string.Join("; ", vehicles.Select(v =>
        {
            var mark = v.GetComponent<EnemyVehicle>();
            var registered = mark == null ? "unregistered"
                : $"score {(mark.Scoring == null ? "none" : mark.Scoring._scoreAmount.ToString())}, marker {(mark.Marker == null ? "none" : mark.Marker.activeInHierarchy ? "on" : "off")}";
            var items = v.Loadout == null ? [] : UnitLoadouts.Read(v.Loadout).Items.Select(item => ItemKey.IsKey(item) ? item : names.Name(item));
            return $"[{v.Index}] '{NameOf(v)}' {(EnemyUnits.Fighting(v) ? "alive" : "destroyed")}, {registered}, fits {string.Join(", ", items.DefaultIfEmpty("nothing"))}";
        }));
    }
}
