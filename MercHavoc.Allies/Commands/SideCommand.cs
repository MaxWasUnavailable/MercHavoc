using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Combat;
using MercHavoc.Allies.Isolation;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Items;
using MercHavoc.Common.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies.Commands;

/// <summary>
///     The debug command of one side's AI vehicles: spawns them with a copy of the player's loadout (on another chassis if
///     named) or of another AI vehicle's, lists, orders, damages and removes them. It only ever touches vehicles of its own
///     side.
/// </summary>
internal abstract class SideCommand : ICommand
{
    /// <summary>The verbs every side command takes.</summary>
    protected const string SharedUsage =
        "spawn [<dx> <dy>] [vehicle | copy <index>] | status | order <follow|engage|hold> [index] | damage <amount> [index] | despawn";

    protected SideCommand(UnitSide side)
    {
        Side = side;
    }

    /// <summary>The side whose vehicles the command handles.</summary>
    protected UnitSide Side { get; }

    /// <summary>The side's vehicles in the scene, in spawn order.</summary>
    protected static IReadOnlyList<AiVehicle> Vehicles(UnitSide side) => AiVehicles.OnSide(side).ToList();

    public abstract string Name { get; }

    public abstract string Usage { get; }

    public abstract string Description { get; }

    public string Execute(IReadOnlyList<string> args)
    {
        if (!AiVehicles.IsAvailable)
            throw new CommandException($"Feature '{AiVehicles.FeatureName}' is disabled");

        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "status")
        {
            case "spawn":
                return Spawn(args.Skip(1).ToList());
            case "status":
                return Status();
            case "order":
            {
                if (args.Count < 2 || !Enum.TryParse<AiOrder>(args[1], true, out var order))
                    throw new CommandException($"Usage: {Name} order <follow|engage|hold> [index]");
                foreach (var vehicle in Select(args, 2))
                    vehicle.Command(order);
                return Status();
            }
            case "damage":
            {
                if (args.Count < 2 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
                    throw new CommandException($"Usage: {Name} damage <amount> [index]");
                foreach (var vehicle in Select(args, 2))
                    vehicle.Health.HandleDamage(amount, DamageType.Kinetic);
                return Status();
            }
            case "despawn":
                foreach (var vehicle in Vehicles(Side))
                    Object.Destroy(vehicle.gameObject);
                return $"{Side}-side AI vehicles removed";
            default:
                return ExecuteMore(args) ?? throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    /// <summary>Runs a verb of the side's own; null for an unknown one.</summary>
    protected abstract string? ExecuteMore(IReadOnlyList<string> args);

    /// <summary>The leader a new vehicle of the side follows, or null.</summary>
    protected abstract Transform? LeaderFor(Rigidbody2D player);

    /// <summary>Where a new vehicle of the side spawns, relative to the player, unless the command gives an offset.</summary>
    protected abstract Vector2 DefaultOffset { get; }

    /// <summary>One line per vehicle of the side.</summary>
    protected string Status()
    {
        var vehicles = Vehicles(Side);
        return vehicles.Count == 0 ? $"No {Side}-side AI vehicles" : string.Join("\n", vehicles.Select(v => v.Describe()));
    }

    /// <summary>The side's vehicles the index at <paramref name="position" /> picks, or all of them without one.</summary>
    protected IReadOnlyList<AiVehicle> Select(IReadOnlyList<string> args, int position)
    {
        if (args.Count <= position)
            return Vehicles(Side);
        var index = Int(args[position]);
        return Vehicles(Side).Where(v => v.Index == index).ToList();
    }

    protected static int Int(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) ? result : throw new CommandException($"'{value}' is not a number");

    protected static float Float(string value) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : throw new CommandException($"'{value}' is not a number");

    private static bool TryFloat(string value, out float result) => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);

    private string Spawn(IReadOnlyList<string> args)
    {
        var player = PlayerUnit.Body();
        var playerLoadout = AiVehicles.PlayerLoadout;
        if (player == null || playerLoadout == null)
            throw new CommandException("No player vehicle has spawned in this scene");

        var offset = DefaultOffset;
        if (args.Count >= 2 && TryFloat(args[0], out var dx) && TryFloat(args[1], out var dy))
        {
            offset = new Vector2(dx, dy);
            args = args.Skip(2).ToList();
        }

        // "copy <index>" takes the loadout of another AI vehicle instead of the player's.
        var source = args.Count == 2 && args[0].ToLowerInvariant() == "copy"
            ? AiVehicles.All.FirstOrDefault(v => v.Index == Int(args[1]))?.Loadout ?? throw new CommandException($"No AI vehicle {args[1]}")
            : playerLoadout;
        var loadout = Object.Instantiate(source);
        loadout.name = $"{source.name} ({Side} side)";
        if (source == playerLoadout && args.Count > 0)
        {
            loadout.SelectedVehicleItem = FindVehicle(string.Join(" ", args));
            loadout.ClearAllModules();
        }

        var before = string.Join(", ", PlayerEvents.Counts());
        var vehicle = AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(player.position + offset), Side, LeaderFor(player),
            $"MercHavoc {Name} ({loadout.SelectedVehicleItem.ItemName})");
        return $"{vehicle.Describe()}{(vehicle.Flip == null ? "" : $"\nflipped {vehicle.Flip}")}\n" +
               $"listeners before: {before}\nlisteners after:  {string.Join(", ", PlayerEvents.Counts())}";
    }

    private static VehicleItemData FindVehicle(string name)
    {
        // The game's own vehicles first, before any added by content mods under the same name.
        var vehicles = ItemCopies.Loaded<VehicleItemData>()
            .Where(v => v.ItemPrefab != null)
            .OrderBy(v => v.UnlockGuid.StartsWith("mod:", StringComparison.OrdinalIgnoreCase))
            .ToList();
        return vehicles.FirstOrDefault(v => string.Equals(v.ItemName, name, StringComparison.OrdinalIgnoreCase))
               ?? vehicles.FirstOrDefault(v => string.Equals(v.name, name, StringComparison.OrdinalIgnoreCase))
               ?? throw new CommandException($"No vehicle '{name}'; known: {string.Join(", ", vehicles.Select(v => v.ItemName).Distinct().OrderBy(n => n))}");
    }
}
