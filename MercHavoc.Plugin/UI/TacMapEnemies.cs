using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Driving;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Squads;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>How the open tac map shows an enemy.</summary>
internal enum MapEnemyKind
{
    /// <summary>With the game's mark of an objective to attack.</summary>
    Marked,

    /// <summary>Where it is, as the squad has it in sight.</summary>
    InSight,

    /// <summary>Where the squad last saw it.</summary>
    LastSeen
}

/// <summary>
///     The enemies on the open tac map: those with an objective's mark, and those the player's unit and its squad know of
///     (<see cref="AiVehicles.KnownOpponents" />), each until it is destroyed or the squad has looked at the place it was last
///     seen at without finding it. No other enemy is among them. Read ten times a second.
/// </summary>
internal static class TacMapEnemies
{
    private const float ReadSeconds = 0.1f;

    private static readonly List<(OrderTarget Enemy, MapEnemyKind Kind)> Shown = [];
    private static readonly HashSet<Transform> Marked = [];

    // How the squad last saw each living enemy, by the object its hitboxes are under; null for one it doesn't know of.
    private static readonly Dictionary<Transform, Sighting<Collider2D>?> Seen = new();
    private static float _read = float.MinValue;

    /// <summary>The enemies and how they are shown; <see cref="OrderTarget.KnownAt" /> is where.</summary>
    public static IReadOnlyList<(OrderTarget Enemy, MapEnemyKind Kind)> Read()
    {
        if (Time.unscaledTime < _read + ReadSeconds)
            return Shown;
        _read = Time.unscaledTime;
        var living = EnemyUnits.Living().Select(OrderSpot.Of).Where(enemy => enemy.Root != null).ToList();
        TacMapWindow.Marked(living, Marked);
        See(living);

        Shown.Clear();
        foreach (var enemy in living)
            if (Marked.Contains(enemy.Root!))
                Shown.Add((enemy, MapEnemyKind.Marked));
            else if (Seen[enemy.Root!] is { } sighting)
                Shown.Add(sighting.InSight ? (enemy, MapEnemyKind.InSight) : (enemy.LastSeenAt(new Vector2(sighting.At.X, sighting.At.Y)), MapEnemyKind.LastSeen));
        return Shown;
    }

    /// <summary>The enemies shown and how many there are in all, for the debug channel.</summary>
    public static string Describe() =>
        $"enemies [{string.Join("; ", Read().Select(shown => $"{shown.Enemy} {shown.Kind} {shown.Enemy.KnownAt.X:0},{shown.Enemy.KnownAt.Y:0} (is at {shown.Enemy.Position.X:0},{shown.Enemy.Position.Y:0})"))}] of {EnemyUnits.Living().Count()}";

    // Of an enemy's hitboxes the one seen last counts.
    private static void See(List<OrderTarget> living)
    {
        Seen.Clear();
        foreach (var enemy in living)
            Seen[enemy.Root!] = null;
        foreach (var sighting in AiVehicles.KnownOpponents())
            for (var part = sighting.Opponent.transform; part != null; part = part.parent)
                if (Seen.TryGetValue(part, out var last))
                {
                    if (last is not { } known || sighting.Time > known.Time)
                        Seen[part] = sighting;
                    break;
                }
    }
}
