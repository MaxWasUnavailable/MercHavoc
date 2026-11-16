using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Combat;
using HarmonyLib;
using MercHavoc.Common.Commands;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using MercHavoc.Damage.Patches;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Damage.Commands;

/// <summary>Lists a vehicle's sections, its pooled health, the shoot-input listeners and the HUD weapon rows.</summary>
internal sealed class SectionsCommand : ICommand
{
    public string Name => "sections";

    public string Usage => "[@vehicle]";

    public string Description =>
        "Lists the weapon sections and pooled health of the player's vehicle, or of the vehicle numbered @n among the vehicles with " +
        "sections (allied units), and the player's shoot-input listeners and HUD weapon rows.";

    public string Execute(IReadOnlyList<string> args)
    {
        var vehicle = Sectioned.Target(args, out _);
        var pooled = vehicle.Pooled;
        var lines = new List<string>
        {
            $"vehicles: {string.Join(", ", SectionDamage.Vehicles.Select((v, i) => $"@{i + 1} {v.name} ({v.Role})"))}",
            $"vehicle: {vehicle.name} ({vehicle.Loadout.SelectedVehicleItem.ItemName}), role {vehicle.Role}",
            $"pooled: health {pooled._currentHealth:0.##}/{pooled._maxHealth:0.##}, armor {pooled._currentArmor:0.##}/{pooled._maxArmor:0.##}, " +
            $"shield {pooled._currentShield:0.##}/{pooled._maxShield:0.##}, dead {pooled.IsDead}",
            $"explosion hits filtered: {ExplosionHits.Filtered}",
            $"shoot listeners: {Shooting.DescribeListeners()}",
            "hud rows: " + string.Join(", ", Object.FindObjectsByType<HudWeaponGroupRowHandler>(FindObjectsSortMode.None)
                .Select(r => $"mount {r._weaponId} ammo {(r._ammoText == null ? "?" : r._ammoText.text)}"))
        };
        lines.AddRange(vehicle.Sections.Select(s => s.Describe()));
        return string.Join("\n", lines);
    }
}

/// <summary>Hits a section, or the vehicle's hull, through its hit handler, as a projectile does.</summary>
internal sealed class DamageCommand : ICommand
{
    public string Name => "damage";

    public string Usage => "<section|hull> <amount> [Kinetic|Explosive|Fire|Laser|Plasma|EMP] [times] [@vehicle]";

    public string Description =>
        "Hits a weapon section of the player's vehicle (or of the vehicle @n, see 'sections'), or its hull, through the hit handler, as a projectile " +
        "does (once, or the given number of times); a section that shares hull hits takes the hit alone, as a hull hit that struck it.";

    public string Execute(IReadOnlyList<string> allArgs)
    {
        var vehicle = Sectioned.Target(allArgs, out var args);
        if (args.Count < 2 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount))
            throw new CommandException($"Usage: {Name} {Usage}");
        var type = args.Count > 2 && Enum.TryParse<DamageType>(args[2], true, out var parsed) ? parsed : DamageType.Kinetic;
        var times = args.Count > 3 && int.TryParse(args[3], out var count) ? count : 1;

        var section = args[0].Equals("hull", StringComparison.OrdinalIgnoreCase) ? null : Sectioned.Section(vehicle, args[0]);
        Action hit = section != null && section.Hits == null
            ? () => section.TakeHullHit(amount, type)
            : () => Sectioned.HitHandler(vehicle, args[0]).HandleHit(amount, type);
        for (var i = 0; i < times; i++)
            hit();
        return new SectionsCommand().Execute(allArgs.Skip(args.Count).ToList());
    }
}

/// <summary>Sets off an explosion centred on a section or the hull, as a grenade or shell does.</summary>
internal sealed class ExplodeCommand : ICommand
{
    private const int PlayerSideLayerMask = 1 << 6;

    public string Name => "explode";

    public string Usage => "<section|hull> <damage> [radius]";

    public string Description => "Sets off an explosion (default radius 3) centred on a weapon section or the hull of the player's vehicle.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || !int.TryParse(args[1], out var damage))
            throw new CommandException($"Usage: {Name} {Usage}");
        var radius = args.Count > 2 ? float.Parse(args[2], CultureInfo.InvariantCulture) : 3f;

        var vehicle = Sectioned.Player();
        var host = new GameObject("MercHavoc explosion");
        try
        {
            host.transform.position = Sectioned.Centre(vehicle, args[0]);
            var explosion = host.AddComponent<ExplosionHandler>();
            explosion._explosionRadius = radius;
            explosion._explosionDamage = damage;
            explosion._damageLayerMask = PlayerSideLayerMask;
            explosion._enableDamageFallof = false;
            explosion._enableHitForce = false;
            explosion._checkLOS = false;
            explosion.Explode();
        }
        finally
        {
            Object.Destroy(host);
        }

        return new SectionsCommand().Execute([]);
    }
}

/// <summary>
///     Casts rays at a section from four sides the way hitscan projectiles do (first collider, then its
///     <see cref="HitHandler" /> in parents), and optionally applies the hit to whatever each ray found.
/// </summary>
internal sealed class SectionProbeCommand : ICommand
{
    private const int PlayerSideLayerMask = 1 << 6;

    public string Name => "section-probe";

    public string Usage => "<section> [damage]";

    public string Description => "Raycasts at a section from four sides on the player layer and reports the hit handler each ray reaches; with damage, applies it.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (args.Count < 1)
            throw new CommandException($"Usage: {Name} {Usage}");
        var vehicle = Sectioned.Player();
        var section = Sectioned.Section(vehicle, args[0]);
        var damage = args.Count > 1 ? float.Parse(args[1], CultureInfo.InvariantCulture) : 0f;
        var center = (Vector2)Sectioned.Centre(vehicle, args[0]);

        var lines = new List<string>();
        foreach (var direction in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
        {
            var hit = Physics2D.Raycast(center - direction * 20f, direction, 40f, PlayerSideLayerMask);
            if (hit.collider == null)
            {
                lines.Add($"from {-direction}: nothing");
                continue;
            }

            var handler = hit.collider.GetComponentInParent<HitHandler>();
            var owner = handler == null ? "no hit handler"
                : vehicle.Sections.FirstOrDefault(s => s.Hits == handler) is { } s ? $"section {s.SectionName}"
                : $"hull ({handler.name})";
            lines.Add($"from {-direction}: {hit.collider.name} ({hit.collider.GetType().Name}) at {hit.point} -> {owner}");
            if (damage > 0f && handler != null)
                handler.HandleHit(damage, DamageType.Kinetic);
        }

        lines.Add(section.Describe());
        return string.Join("\n", lines);
    }
}

/// <summary>Raises the game's shoot input for weapon groups, as held fire buttons do.</summary>
internal sealed class FireCommand : ICommand
{
    public string Name => "fire";

    public string Usage => "<group[,group...]|all> [frames]";

    public string Description => "Raises the shoot input for weapon groups (0-3) for a number of frames (default 60) and reports the shots per mount.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (args.Count < 1)
            throw new CommandException($"Usage: {Name} {Usage}");
        List<int> groups;
        try
        {
            groups = args[0] == "all" ? [0, 1, 2, 3] : args[0].Split(',').Select(int.Parse).ToList();
        }
        catch (FormatException)
        {
            throw new CommandException($"Usage: {Name} {Usage}");
        }

        var frames = args.Count > 1 ? int.Parse(args[1]) : 60;
        DamageRuntime.Instance.StartCoroutine(Shooting.Fire(Sectioned.Player(), groups, frames));
        return $"Firing groups {string.Join(",", groups)} for {frames} frames; listeners: {Shooting.DescribeListeners()}";
    }
}

/// <summary>Adds a section on any transform of the player's vehicle, for mapping a new chassis.</summary>
internal sealed class SectionAttachCommand : ICommand
{
    public string Name => "section-attach";

    public string Usage => "<transform name> [section name] [share] [hull share] (use _ for spaces)";

    public string Description =>
        "Adds a weapon section on a named transform of the player's vehicle, with the weapon mounts below it (default share 0.25); " +
        "with a hull share, it takes that share of the hull's hits instead of a hitbox.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (args.Count < 1)
            throw new CommandException($"Usage: {Name} {Usage}");
        var vehicle = Sectioned.Player();
        var transformName = args[0].Replace('_', ' ');
        var root = vehicle.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == transformName)
                   ?? throw new CommandException($"No transform '{transformName}' under {vehicle.name}");
        var share = args.Count > 2 ? double.Parse(args[2], CultureInfo.InvariantCulture) : ArmDiscovery.DefaultShare;
        var hullShare = args.Count > 3 ? double.Parse(args[3], CultureInfo.InvariantCulture) : 0;
        var section = vehicle.AddSection(args.Count > 1 ? args[1] : root.name, root, share, share, hullShare);
        return $"{section.Describe()}\nroot path: {SectionDamage.PathOf(root, vehicle.transform)}";
    }
}

internal static class Sectioned
{
    public static SectionedVehicle Player() => SectionDamage.Player ?? throw new CommandException("The player's vehicle has no weapon sections");

    /// <summary>The vehicle a trailing <c>@n</c> names (1-based among the vehicles with sections), else the player's; <paramref name="rest" /> holds the other arguments.</summary>
    public static SectionedVehicle Target(IReadOnlyList<string> args, out IReadOnlyList<string> rest)
    {
        var last = args.Count > 0 ? args[args.Count - 1] : "";
        if (!last.StartsWith("@"))
        {
            rest = args;
            return Player();
        }

        rest = args.Take(args.Count - 1).ToList();
        var vehicles = SectionDamage.Vehicles;
        return int.TryParse(last.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) && index >= 1 && index <= vehicles.Count
            ? vehicles[index - 1]
            : throw new CommandException($"No vehicle {last}; {vehicles.Count} vehicle(s) have sections");
    }

    public static WeaponSection Section(SectionedVehicle vehicle, string name) =>
        vehicle.Find(name) ?? throw new CommandException($"No section '{name}'; sections: {string.Join(", ", vehicle.Sections.Select(s => s.SectionName))}");

    /// <summary>The hit handler of a section, or of the hull for <c>hull</c>.</summary>
    public static HitHandler HitHandler(SectionedVehicle vehicle, string target)
    {
        if (IsHull(target))
            return vehicle.Hull.FirstOrDefault() ?? throw new CommandException("No hull hit handler");
        var section = Section(vehicle, target);
        if (section.Hits == null)
            throw new CommandException($"Section '{section.SectionName}' has no hitbox; it takes {PaperDoll.Percent(section.HullShare)} of the hull's hits");
        return section.Hits;
    }

    /// <summary>The centre of a section's hitbox, or of its root for a section that shares hull hits, or of the hull's first collider for <c>hull</c>.</summary>
    public static Vector3 Centre(SectionedVehicle vehicle, string target)
    {
        if (IsHull(target))
        {
            var hull = HitHandler(vehicle, target);
            return hull.GetComponent<Collider2D>() is { } collider ? collider.bounds.center : hull.transform.position;
        }

        var section = Section(vehicle, target);
        return section.Hitbox == null ? section.Root.position : section.Hitbox.bounds.center;
    }

    private static bool IsHull(string target) => target.Equals("hull", StringComparison.OrdinalIgnoreCase);
}

/// <summary>The game's shoot input, raised as held fire buttons raise it.</summary>
internal static class Shooting
{
    public static IEnumerator Fire(SectionedVehicle vehicle, IReadOnlyCollection<int> groups, int frames)
    {
        var shots = new Dictionary<int, int>();
        var weapons = vehicle.GetComponentsInChildren<PlayerWeaponHandler>();
        var counters = weapons.Select(weapon =>
        {
            var mount = weapon.WeaponId;
            UnityEngine.Events.UnityAction count = () => shots[mount] = shots.TryGetValue(mount, out var n) ? n + 1 : 1;
            weapon.OnPlayerShot.AddListener(count);
            return (weapon, count);
        }).ToList();

        var shoot = Listeners();
        for (var i = 0; i < frames && shoot != null; i++)
        {
            foreach (var group in groups)
                shoot(group);
            yield return null;
        }

        foreach (var (weapon, count) in counters.Where(c => c.weapon != null))
            weapon.OnPlayerShot.RemoveListener(count);
        SectionDamage.Logger.Info($"Fired groups {string.Join(",", groups)} for {frames} frames; shots by mount: " +
                                  (shots.Count == 0 ? "none" : string.Join(", ", shots.OrderBy(e => e.Key).Select(e => $"mount {e.Key}: {e.Value}"))));
    }

    public static string DescribeListeners()
    {
        var shoot = Listeners();
        if (shoot == null)
            return "none";
        return string.Join(", ", shoot.GetInvocationList().Select(d => d.Target switch
        {
            PlayerWeaponHandler w => $"PlayerWeaponHandler(mount {w.WeaponId})",
            Object o => o.GetType().Name,
            _ => d.Method.Name
        }));
    }

    // The event's backing field: C# lets only the declaring class raise an event.
    private static PlayerInputController.ShootAction? Listeners() =>
        (PlayerInputController.ShootAction?)AccessTools.Field(typeof(PlayerInputController), nameof(PlayerInputController.OnShoot)).GetValue(null);
}
