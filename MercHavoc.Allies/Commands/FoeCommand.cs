using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Allies.Isolation;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies.Commands;

/// <summary>Spawns, orders and inspects enemy-side AI vehicles, and checks their side flip and isolation.</summary>
internal sealed class FoeCommand : SideCommand
{
    private static int _playerDeaths;

    public FoeCommand() : base(UnitSide.Enemy)
    {
        PlayerHealthManager.OnPlayerDeath += () => _playerDeaths++;
    }

    public override string Name => "foe";

    public override string Usage => $"{SharedUsage} | hooks [index]";

    public override string Description =>
        "Spawns an enemy-side AI vehicle with a copy of the player's loadout (on another chassis if named), 60 units ahead of the player " +
        "unless an offset is given, lists, orders, damages and removes enemy-side AI vehicles, and shows their hitbox layers, " +
        "projectile templates, death effect listeners, player bridges and player-event subscriptions, with the number of times " +
        "the player's death was raised this session.";

    protected override Vector2 DefaultOffset => new(0f, 60f);

    protected override Transform? LeaderFor(Rigidbody2D player) => null;

    protected override string? ExecuteMore(IReadOnlyList<string> args) =>
        args[0].ToLowerInvariant() == "hooks"
            ? string.Join("\n", Select(args, 1).Select(Hooks).DefaultIfEmpty("No enemy-side AI vehicles")) + $"\nplayer deaths raised: {_playerDeaths}"
            : null;

    private static string Hooks(AiVehicle vehicle)
    {
        var colliders = vehicle.GetComponentsInChildren<Collider2D>(true)
            .GroupBy(c => $"{c.gameObject.layer}{(c.isTrigger ? " trigger" : "")}{(c.enabled ? "" : " off")}")
            .Select(g => $"layer {g.Key} x{g.Count()}");
        var templates = vehicle.Templates;
        var bullets = vehicle.GetComponentsInChildren<ProjectileWeaponHandler>(true).Select(p => p._bulletPrefab)
            .Concat(vehicle.GetComponentsInChildren<WeaponHandler>(true).Select(w => w._bulletPrefab))
            .Where(b => b != null)
            .Select(b => $"{b.name} ({(templates != null && b.transform.IsChildOf(templates) ? "template" : "ORIGINAL")}, layer {b.layer})");
        var deathEffects = vehicle.GetComponentsInChildren<OnPlayerDeath>(true)
            .SelectMany(e => Enumerable.Range(0, e.OnPlayerDeathEvent.GetPersistentEventCount())
                .Select(i => $"{Describe(e.OnPlayerDeathEvent.GetPersistentTarget(i), vehicle.transform)}.{e.OnPlayerDeathEvent.GetPersistentMethodName(i)}"));
        return $"[{vehicle.Index}] {vehicle.name}: colliders [{string.Join(", ", colliders)}]; " +
               $"projectiles [{string.Join(", ", bullets.Distinct())}]; " +
               $"templates [{(templates == null ? "none" : string.Join(", ", templates.Cast<Transform>().Select(t => $"{t.name} layer {t.gameObject.layer}")))}]; " +
               $"death effect listeners [{string.Join(", ", deathEffects)}]; " +
               $"PlayerHealthHandler {vehicle.GetComponentsInChildren<PlayerHealthHandler>(true).Length}; " +
               $"still subscribed to player events: {string.Join("; ", PlayerEvents.Remaining(vehicle.transform).DefaultIfEmpty("none"))}";
    }

    // A persistent listener's target: its type, and whether it lives inside the vehicle.
    private static string Describe(Object? target, Transform root)
    {
        if (target == null)
            return "none";
        var place = target switch
        {
            Component c => c.transform.IsChildOf(root) ? "in vehicle" : $"OUTSIDE '{c.transform.root.name}'",
            GameObject g => g.transform.IsChildOf(root) ? "in vehicle" : $"OUTSIDE '{g.transform.root.name}'",
            _ => "asset"
        };
        return $"{target.GetType().Name} '{target.name}' ({place})";
    }
}
