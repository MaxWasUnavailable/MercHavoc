using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Combat;
using HarmonyLib;
using MercHavoc.Allies.Isolation;
using MercHavoc.Common.Commands;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies.Commands;

/// <summary>Spawns, orders and inspects allied units, and checks their isolation from the player's vehicle.</summary>
internal sealed class AllyCommand : ICommand
{
    public string Name => "ally";

    public string Usage =>
        "spawn [vehicle] | status | order <follow|engage|hold> [index] | damage <amount> [index] | toggle <index> | listeners | " +
        "input-test [frames] | teleport <index> (<dx> <dy> | trigger) | player-warp (<dx> <dy> | enemy [distance]) | despawn";

    public string Description =>
        "Spawns an allied unit with a copy of the player's loadout (on another chassis if named), lists, orders, damages, disables or " +
        "enables allied units, shows their player-event subscriptions, raises the player's input to check it moves only the player, " +
        "moves an allied unit (into a mission trigger) or the player, and removes allied units.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (!AlliedUnits.IsAvailable)
            throw new CommandException($"Feature '{AlliedUnits.FeatureName}' is disabled");

        var units = AlliedUnits.All;
        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "status")
        {
            case "spawn":
                return Spawn(args.Count > 1 ? string.Join(" ", args.Skip(1)) : null);
            case "status":
                return units.Count == 0 ? "No allied units" : string.Join("\n", units.Select(u => u.Describe()));
            case "order":
            {
                if (args.Count < 2 || !Enum.TryParse<AllyOrder>(args[1], true, out var order))
                    throw new CommandException($"Usage: {Name} order <follow|engage|hold> [index]");
                foreach (var unit in Select(args, 2))
                    unit.Command(order);
                return Status();
            }
            case "damage":
            {
                if (args.Count < 2 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
                    throw new CommandException($"Usage: {Name} damage <amount> [index]");
                foreach (var unit in Select(args, 2))
                    unit.Health.HandleDamage(amount, DamageType.Kinetic);
                return Status();
            }
            case "toggle":
            {
                if (args.Count < 2)
                    throw new CommandException($"Usage: {Name} toggle <index>");
                foreach (var unit in Select(args, 1))
                    unit.gameObject.SetActive(!unit.gameObject.activeSelf);
                return Listeners();
            }
            case "listeners":
                return Listeners();
            case "input-test":
            {
                var frames = args.Count > 1 ? Int(args[1]) : 120;
                var runner = units.FirstOrDefault(u => u.isActiveAndEnabled) ?? throw new CommandException("No active allied unit");
                runner.StartCoroutine(RaiseInput(Vector2.right, frames));
                return $"Raising the player's move and shoot input for {frames} frames; before:\n{Status()}";
            }
            case "teleport":
                return Teleport(args);
            case "player-warp":
                return WarpPlayer(args);
            case "despawn":
                foreach (var unit in units)
                    Object.Destroy(unit.gameObject);
                return "Allied units removed";
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static string Spawn(string? vehicleName)
    {
        var player = AlliedUnits.PlayerVehicle;
        var playerLoadout = AlliedUnits.PlayerLoadout;
        if (player == null || playerLoadout == null)
            throw new CommandException("No player vehicle has spawned in this scene");

        var loadout = Object.Instantiate(playerLoadout);
        loadout.name = $"{playerLoadout.name} (ally)";
        if (vehicleName != null)
        {
            loadout.SelectedVehicleItem = FindVehicle(vehicleName);
            loadout.ClearAllModules();
        }

        var before = string.Join(", ", PlayerEvents.Counts());
        var unit = AlliedUnits.Spawn(loadout, AlliedUnits.FreeSpotNear(player.transform.position), player.transform,
            $"MercHavoc ally ({loadout.SelectedVehicleItem.ItemName})");
        return $"{unit.Describe()}\nlisteners before: {before}\nlisteners after:  {string.Join(", ", PlayerEvents.Counts())}";
    }

    private static VehicleItemData FindVehicle(string name)
    {
        var vehicles = Resources.FindObjectsOfTypeAll<VehicleItemData>().Where(v => v.ItemPrefab != null).ToList();
        return vehicles.FirstOrDefault(v => string.Equals(v.ItemName, name, StringComparison.OrdinalIgnoreCase))
               ?? vehicles.FirstOrDefault(v => string.Equals(v.name, name, StringComparison.OrdinalIgnoreCase))
               ?? throw new CommandException($"No vehicle '{name}'; known: {string.Join(", ", vehicles.Select(v => v.ItemName).Distinct().OrderBy(n => n))}");
    }

    private static string Listeners() =>
        string.Join("\n", new[] { $"counts: {string.Join(", ", PlayerEvents.Counts())}" }
            .Concat(AlliedUnits.All.Select(u =>
                $"[{u.Index}] {u.name} active {u.gameObject.activeSelf}, still subscribed: " +
                string.Join("; ", PlayerEvents.Remaining(u.transform).DefaultIfEmpty("none")))));

    private static string Teleport(IReadOnlyList<string> args)
    {
        if (args.Count < 3)
            throw new CommandException("Usage: ally teleport <index> (<dx> <dy> | trigger)");
        var unit = Select(args, 1).FirstOrDefault() ?? throw new CommandException($"No allied unit {args[1]}");

        if (args[2] == "trigger")
        {
            var triggers = Object.FindObjectsByType<CollisionTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var trigger = triggers
                .Select(t => (trigger: t, collider: t.GetComponentInChildren<Collider2D>()))
                .Where(t => t.trigger.isActiveAndEnabled && t.collider != null && t.collider.enabled)
                .OrderBy(t => ((Vector2)t.collider.bounds.center - unit.Position).sqrMagnitude)
                .FirstOrDefault();
            if (trigger.trigger == null)
                throw new CommandException($"No active mission trigger with a collider in the scene ({triggers.Length} trigger(s) in all)");
            unit.Teleport(trigger.collider.bounds.center);
            var parent = trigger.trigger.transform.parent;
            return $"Moved {unit.name} into trigger '{trigger.trigger.name}' (parent '{(parent == null ? "none" : parent.name)}') " +
                   $"at {trigger.collider.bounds.center.x:0.#},{trigger.collider.bounds.center.y:0.#}";
        }

        if (args.Count < 4)
            throw new CommandException("Usage: ally teleport <index> (<dx> <dy> | trigger)");
        var player = AlliedUnits.PlayerVehicle;
        var origin = player == null ? unit.Position : (Vector2)player.transform.position;
        unit.Teleport(AlliedUnits.FreeSpotNear(origin + new Vector2(Float(args[2]), Float(args[3]))));
        return unit.Describe();
    }

    private static string WarpPlayer(IReadOnlyList<string> args)
    {
        var vehicle = AlliedUnits.PlayerVehicle;
        if (vehicle == null)
            throw new CommandException("No player vehicle");
        var body = vehicle.GetComponentInChildren<Rigidbody2D>();

        Vector2 destination;
        if (args.Count >= 2 && args[1] == "enemy")
        {
            var distance = args.Count > 2 ? Float(args[2]) : 40f;
            var enemy = Physics2D.OverlapCircleAll(body.position, 1000f, 1 << 9)
                            .Where(c => c.GetComponentInParent<HitHandler>() != null && ((Vector2)c.bounds.center - body.position).magnitude > distance + 5f)
                            .OrderBy(c => ((Vector2)c.bounds.center - body.position).sqrMagnitude)
                            .FirstOrDefault()
                        ?? throw new CommandException("No enemy within 1000");
            var away = body.position - (Vector2)enemy.bounds.center;
            destination = (Vector2)enemy.bounds.center + (away.sqrMagnitude > 0.01f ? away.normalized : Vector2.down) * distance;
        }
        else if (args.Count >= 3)
        {
            destination = body.position + new Vector2(Float(args[1]), Float(args[2]));
        }
        else
        {
            throw new CommandException("Usage: ally player-warp (<dx> <dy> | enemy [distance])");
        }

        body.position = destination;
        body.linearVelocity = Vector2.zero;
        return $"Player at {destination.x:0.#},{destination.y:0.#}";
    }

    // Raises the player's move and shoot input for a number of frames, as held keys would.
    private static IEnumerator RaiseInput(Vector2 move, int frames)
    {
        var moveField = AccessTools.Field(typeof(PlayerInputController), nameof(PlayerInputController.OnMove));
        var shootField = AccessTools.Field(typeof(PlayerInputController), nameof(PlayerInputController.OnShoot));
        for (var i = 0; i < frames; i++)
        {
            ((PlayerInputController.MoveAction?)moveField.GetValue(null))?.Invoke(move, false);
            var shoot = (PlayerInputController.ShootAction?)shootField.GetValue(null);
            for (var group = 0; group < 4; group++)
                shoot?.Invoke(group);
            yield return null;
        }

        ((PlayerInputController.MoveAction?)moveField.GetValue(null))?.Invoke(Vector2.zero, false);
        AlliedUnits.Logger.Info($"Raised the player's move {move} and shoot input for {frames} frames; after:\n{Status()}");
    }

    private static string Status() => string.Join("\n", AlliedUnits.All.Select(u => u.Describe()));

    private static IEnumerable<AlliedUnit> Select(IReadOnlyList<string> args, int position)
    {
        if (args.Count <= position)
            return AlliedUnits.All.ToList();
        var index = Int(args[position]);
        return AlliedUnits.All.Where(u => u.Index == index).ToList();
    }

    private static int Int(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) ? result : throw new CommandException($"'{value}' is not a number");

    private static float Float(string value) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : throw new CommandException($"'{value}' is not a number");
}
