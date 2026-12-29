using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Combat;
using DataManager;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Factions;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using Units.ComponentSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     Drives a mission through the game's own flow: select and load, finish (end screen), exit (after-mission
///     handlers), the player's unit or enemy units destroyed, a strike of the outfit's base called, and an enemy-side vehicle of a variant spawned. Only with a loaded outfit, since loading and exiting a
///     mission write the outfit's save. <c>start</c> loads the mission without a contract, past the contract-only rule
///     (<see cref="ContractOnlyMissions" />).
/// </summary>
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentArmor))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxArmor))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentShield))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxShield))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._essentialComponents))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._coreName))]
[RequiresMember(typeof(Interactor), nameof(Interactor._selectedInteractable))]
[RequiresMember(typeof(Interactor), nameof(Interactor.Interact))]
internal sealed class MissionCommand : ICommand
{
    public string Name => "merc-mission";

    // Ahead of the player's unit.
    private static readonly Vector2 DefaultOffset = new(0f, 60f);

    private const string FoeUsage = "merc-mission foe <variant> [<dx> <dy>] [<faction> | x<factor>]";

    public string Usage => "list | start <index> | finish | exit | die | damage <amount> | kill [<count>] | interact | spawns [stop] | enemies [remove [<count>]] | strike [<dx> <dy>] | foe <variant> [<dx> <dy>] [<faction> | x<factor>]";

    public string Description =>
        "Lists, starts (without a contract, for testing), finishes or exits a mission through the game's flow, destroys " +
        "the player's unit through its own health so the game's death flow runs, deals it kinetic damage through its shield, armour and health, destroys the nearest enemy units (one " +
        "by default) through their essential components or health, presses the interact key for the player's unit (the interactable " +
        "it has in reach, as the HUD prompt shows), or lists the enemy spawners still bringing in enemies and " +
        "counts the enemy units alive, with stop deactivating the spawners other than the contract's force, or lists the " +
        "enemy units alive as force, objective target, left or from a map spawner, with remove taking the nearest ones (one " +
        "by default) off the map without their death, calls the first strike of the outfit's base left on a spot off the player's unit " +
        "(60 units ahead unless an offset is given), or spawns an enemy-side vehicle of a variant 60 units ahead of the " +
        "player's unit unless an offset is given, dealing the default damage factor of enemy-side vehicles, a faction's or one given as x<factor> " +
        "(with a loaded outfit).";

    public string Execute(IReadOnlyList<string> args)
    {
        if (!OutfitSession.IsActive)
            throw new CommandException($"{Name} needs a loaded outfit");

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
            case "damage" when args.Count > 1 && float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount):
                return Damage(amount);
            case "interact":
                return Interact();
            case "kill":
                return Kill(args.Count > 1 && int.TryParse(args[1], out var count) ? count : 1);
            case "spawns":
                return Spawns(args.Count > 1 && args[1].ToLowerInvariant() == "stop");
            case "enemies":
                return Enemies(args);
            case "strike":
                return Strike(args);
            case "foe":
                return Foe(args);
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

    // Deals the player's unit kinetic damage as a hit does, through its shield and armour to its health.
    private static string Damage(float amount)
    {
        var player = Object.FindAnyObjectByType<PlayerHealthHandler>();
        var health = player == null ? null : player.GetComponent<HealthHandler>();
        if (health == null || health.IsDead)
            throw new CommandException("No player unit in the scene");

        health.HandleDamage(amount, DamageType.Kinetic);
        return $"Dealt {amount:0.#} kinetic damage to the player's unit: health {health._currentHealth:0.#}/{health._maxHealth:0.#} " +
               $"armor {health._currentArmor:0.#}/{health._maxArmor:0.#} shield {health._currentShield:0.#}/{health._maxShield:0.#}";
    }

    // Interacts as the interact key does (PlayerInputController.OnInteract -> Interactor.Interact): with the interactable
    // the player's unit has selected.
    private static string Interact()
    {
        var interactor = Object.FindAnyObjectByType<Interactor>();
        if (interactor == null)
            throw new CommandException("No player unit in the scene");
        var selected = interactor._selectedInteractable;
        if (selected == null)
            throw new CommandException("Nothing to interact with in reach of the player's unit");
        var prompt = selected.InteractionPrompt;
        interactor.Interact();
        return $"Interacted with '{prompt}'";
    }

    // Destroys the nearest enemy units through their own death flow (EnemyUnit.Kill).
    private static string Kill(int count)
    {
        var enemies = Nearest(count);
        if (enemies.Count == 0)
            throw new CommandException("No enemy units in the scene");

        var names = enemies.Select(unit => unit.Name).ToList();
        foreach (var unit in enemies)
            unit.Kill();
        return $"Destroyed {string.Join(", ", names)}";
    }

    // Calls a strike of the outfit's base as its key does, with the pointer on the spot.
    private static string Strike(IReadOnlyList<string> args)
    {
        var player = PlayerUnit.Position() ?? throw new CommandException("No player unit in the scene");
        var spot = player + (Offset(args.Skip(1).ToList()) ?? DefaultOffset);
        return FireSupport.Call(spot) ? $"Strike called on ({spot.x:0}, {spot.y:0})" : throw new CommandException("No strike left to call");
    }

    // The offset the first two of args give, or null when they aren't numbers.
    private static Vector2? Offset(IReadOnlyList<string> args) =>
        args.Count >= 2 && float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var dx) &&
        float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var dy)
            ? new Vector2(dx, dy)
            : null;

    // Spawns an enemy-side vehicle of a variant through the game mode's adapter, ahead of the player's unit, with a
    // faction's damage factor (at the running contract's difficulty, else at 1) and fighting distance, or the defaults with
    // the damage factor given as x<factor>.
    private static string Foe(IReadOnlyList<string> args)
    {
        if (args.Count < 2)
            throw new CommandException($"Usage: {FoeUsage}");
        var variant = UnitVariants.Current.Find(args[1]) ?? throw new CommandException($"No variant '{args[1]}'");
        var player = PlayerUnit.Position() ?? throw new CommandException("No player unit in the scene");
        var rest = args.Skip(2).ToList();
        var given = Offset(rest);
        var offset = given ?? DefaultOffset;
        if (given != null)
            rest = rest.Skip(2).ToList();

        var faction = rest.Count == 0 || IsFactor(rest[0]) ? null : ContractRules.Content?.Faction(rest[0]) ?? throw new CommandException($"No faction '{rest[0]}'; usage: {FoeUsage}");
        var damage = faction?.VehicleDamage.At(ContractRun.Contract?.Difficulty ?? 1) ?? (rest.Count == 0 ? Faction.DefaultVehicleDamage : Factor(rest[0]));
        var distance = faction?.FightingDistanceOf(variant.Id) ?? FightingDistance.Default;
        try
        {
            var vehicle = EnemyVehicles.Spawn(variant, AiVehicles.FreeSpotNear(player + offset, GroundSpots.Walkable), damage, distance);
            vehicle.Command(AiOrder.Engage);
            return $"{vehicle.Describe()}\nkill name '{EnemyVehicles.NameOf(vehicle)}'";
        }
        catch (InvalidOperationException e)
        {
            throw new CommandException(e.Message);
        }
    }

    private static bool IsFactor(string arg) => arg.StartsWith("x", StringComparison.OrdinalIgnoreCase);

    private static double Factor(string arg) =>
        double.TryParse(arg.Substring(1), NumberStyles.Float, CultureInfo.InvariantCulture, out var factor) && factor > 0
            ? factor
            : throw new CommandException($"'{arg}' isn't a positive factor such as x0.5");

    private static string Enemies(IReadOnlyList<string> args)
    {
        if (args.Count > 1 && args[1].ToLowerInvariant() == "remove")
        {
            var removed = MapEnemies.Remove(Nearest(args.Count > 2 && int.TryParse(args[2], out var count) ? count : 1));
            return removed.Count == 0 ? "No enemy units in the scene" : $"Removed {string.Join(", ", removed)}";
        }

        return MapEnemies.List() is { Count: > 0 } enemies ? $"{enemies.Count} enemy unit(s) alive:\n{string.Join("\n", enemies)}" : "No enemy units alive";
    }

    // The living enemy units nearest the player's unit.
    private static List<EnemyUnit> Nearest(int count)
    {
        var from = PlayerUnit.Position() ?? Vector2.zero;
        return EnemyUnits.Living().OrderBy(unit => (unit.Position - from).sqrMagnitude).Take(count).ToList();
    }

    private static string Spawns(bool stop)
    {
        if (EnemySpawns.Current() is not { Ongoing: { } ongoing, Alive: var alive })
            throw new CommandException("The enemy spawners can't be checked");
        if (stop)
            return EnemySpawns.Stop() is { Count: > 0 } stopped ? $"Deactivated {string.Join(", ", stopped)}" : "No ongoing spawners";
        return $"{(ongoing.Count > 0 ? $"Still spawning: {string.Join(", ", ongoing)}" : "Nothing is spawning")}; enemy units alive: {alive}";
    }

    private static List<MissionData> Missions()
    {
        var manager = Object.FindAnyObjectByType<MissionDataManager>();
        if (manager == null)
            throw new CommandException("The game's managers are not loaded yet");
        return manager._missionData.Missions.Where(m => m != null).ToList();
    }
}
