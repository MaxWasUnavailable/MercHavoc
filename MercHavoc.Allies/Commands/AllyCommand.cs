using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MercHavoc.Allies.Isolation;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies.Commands;

/// <summary>Spawns, orders and inspects player-side AI vehicles, and checks their isolation from the player's vehicle.</summary>
internal sealed class AllyCommand : SideCommand
{
    public AllyCommand() : base(UnitSide.Player)
    {
    }

    public override string Name => "ally";

    public override string Usage =>
        $"{SharedUsage} | toggle <index> | listeners | input-test [frames] | teleport <index> (<dx> <dy> [exact] | trigger) | " +
        "player-warp (<dx> <dy> | enemy [distance]) | aim (<x> <y> | off) | stance <aggressive|defensive|evasive|none> [index]";

    public override string Description =>
        "Spawns a player-side AI vehicle with a copy of the player's loadout (on another chassis if named), lists, orders, damages, " +
        "disables or enables player-side AI vehicles, shows their player-event subscriptions, raises the player's input to check it " +
        "moves only the player, moves a vehicle (to a free spot, exactly, or into a mission trigger) or the player, pins the player's aim at a " +
        "point for the squads' fire lane (or releases it), sets the stance of the vehicles that take one (escorted ones don't), and removes the player-side AI vehicles.";

    protected override Vector2 DefaultOffset => Vector2.zero;

    protected override Transform? LeaderFor(Rigidbody2D player) => player.transform;

    protected override string? ExecuteMore(IReadOnlyList<string> args)
    {
        switch (args[0].ToLowerInvariant())
        {
            case "toggle":
            {
                if (args.Count < 2)
                    throw new CommandException($"Usage: {Name} toggle <index>");
                foreach (var vehicle in Select(args, 1))
                    vehicle.gameObject.SetActive(!vehicle.gameObject.activeSelf);
                return Listeners();
            }
            case "listeners":
                return Listeners();
            case "stance":
            {
                if (args.Count < 2)
                    throw new CommandException($"Usage: {Name} stance <aggressive|defensive|evasive|none> [index]");
                var stance = StanceNamed(args[1]);
                foreach (var vehicle in Select(args, 2).Where(v => v.TakesStance))
                    vehicle.Stance = stance;
                return Status();
            }
            case "input-test":
            {
                var frames = args.Count > 1 ? Int(args[1]) : 120;
                var runner = Vehicles(Side).FirstOrDefault(v => v.isActiveAndEnabled) ?? throw new CommandException("No active player-side AI vehicle");
                runner.StartCoroutine(RaiseInput(Vector2.right, frames));
                return $"Raising the player's move and shoot input for {frames} frames; before:\n{Status()}";
            }
            case "teleport":
                return Teleport(args);
            case "player-warp":
                return WarpPlayer(args);
            case "aim":
                if (args.Count == 2 && args[1] == "off")
                {
                    PlayerAim.Pin(null);
                    return "Aim released";
                }

                if (args.Count < 3)
                    throw new CommandException($"Usage: {Name} aim (<x> <y> | off)");
                PlayerAim.Pin(new Vector2(Float(args[1]), Float(args[2])));
                return $"Aim pinned at {args[1]},{args[2]}";
            default:
                return null;
        }
    }

    private static string Listeners() =>
        string.Join("\n", new[] { $"counts: {string.Join(", ", PlayerEvents.Counts())}" }
            .Concat(AiVehicles.All.Select(v =>
                $"[{v.Index}] {v.name} ({v.Side} side) active {v.gameObject.activeSelf}, still subscribed: " +
                string.Join("; ", PlayerEvents.Remaining(v.transform).DefaultIfEmpty("none")))));

    private string Teleport(IReadOnlyList<string> args)
    {
        if (args.Count < 3)
            throw new CommandException($"Usage: {Name} teleport <index> (<dx> <dy> [exact] | trigger)");
        var vehicle = Select(args, 1).FirstOrDefault() ?? throw new CommandException($"No player-side AI vehicle {args[1]}");

        if (args[2] == "trigger")
        {
            var triggers = Object.FindObjectsByType<CollisionTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var trigger = triggers
                .Select(t => (trigger: t, collider: t.GetComponentInChildren<Collider2D>()))
                .Where(t => t.trigger.isActiveAndEnabled && t.collider != null && t.collider.enabled)
                .OrderBy(t => ((Vector2)t.collider.bounds.center - vehicle.Position).sqrMagnitude)
                .FirstOrDefault();
            if (trigger.trigger == null)
                throw new CommandException($"No active mission trigger with a collider in the scene ({triggers.Length} trigger(s) in all)");
            vehicle.Teleport(trigger.collider.bounds.center);
            var parent = trigger.trigger.transform.parent;
            return $"Moved {vehicle.name} into trigger '{trigger.trigger.name}' (parent '{(parent == null ? "none" : parent.name)}') " +
                   $"at {trigger.collider.bounds.center.x:0.#},{trigger.collider.bounds.center.y:0.#}";
        }

        if (args.Count < 4)
            throw new CommandException($"Usage: {Name} teleport <index> (<dx> <dy> [exact] | trigger)");
        var origin = PlayerUnit.Position() ?? vehicle.Position;
        var spot = origin + new Vector2(Float(args[2]), Float(args[3]));
        vehicle.Teleport(args.Count > 4 && args[4] == "exact" ? spot : AiVehicles.FreeSpotNear(spot));
        return vehicle.Describe();
    }

    private string WarpPlayer(IReadOnlyList<string> args)
    {
        var body = PlayerUnit.Body();
        if (body == null)
            throw new CommandException("No player vehicle");

        Vector2 destination;
        if (args.Count >= 2 && args[1] == "enemy")
        {
            var distance = args.Count > 2 ? Float(args[2]) : 40f;
            var enemy = Physics2D.OverlapCircleAll(body.position, 1000f, 1 << UnitSides.EnemyLayer)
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
            throw new CommandException($"Usage: {Name} player-warp (<dx> <dy> | enemy [distance])");
        }

        body.position = destination;
        body.linearVelocity = Vector2.zero;
        return $"Player at {destination.x:0.#},{destination.y:0.#}";
    }

    // Raises the player's move and shoot input for a number of frames, as held keys would.
    private IEnumerator RaiseInput(Vector2 move, int frames)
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
        AiVehicles.Logger.Info($"Raised the player's move {move} and shoot input for {frames} frames; after:\n{Status()}");
    }
}
