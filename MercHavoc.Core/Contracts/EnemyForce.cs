using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>What is known about a running mission's enemies.</summary>
/// <param name="Ongoing">What keeps bringing in enemies (spawners, the force's armed reinforcements), by name; null when it can't be checked.</param>
/// <param name="Alive">The enemy units alive; null when they can't be counted.</param>
public sealed record MissionEnemies(IReadOnlyList<string>? Ongoing, int? Alive)
{
    /// <summary>A mission with nothing bringing in enemies and no enemy alive.</summary>
    public static readonly MissionEnemies Cleared = new([], 0);

    /// <summary>A mission whose enemies can't be checked.</summary>
    public static readonly MissionEnemies Unknown = new(null, null);
}

/// <summary>Whether a contract's mission fields a finite number of enemies and whether its area is safe.</summary>
public static class EnemyForce
{
    /// <summary>
    ///     True when <paramref name="contract" /> fields a finite force (<see cref="Contract.HasFiniteForce" />) and nothing
    ///     keeps bringing in enemies; false without a force, while something is, or when that can't be checked.
    /// </summary>
    public static bool Finite(Contract contract, MissionEnemies enemies) =>
        contract.HasFiniteForce && enemies.Ongoing is { Count: 0 };

    /// <summary>True when the enemies are <see cref="Finite" /> and none is alive.</summary>
    public static bool AreaSafe(Contract contract, MissionEnemies enemies) =>
        Finite(contract, enemies) && enemies.Alive == 0;
}
