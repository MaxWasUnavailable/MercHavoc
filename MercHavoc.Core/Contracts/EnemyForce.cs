using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>What is known about a running mission's enemy spawners.</summary>
/// <param name="Ongoing">The spawners that keep bringing in enemies, by name; null when they can't be checked.</param>
public sealed record MissionSpawns(IReadOnlyList<string>? Ongoing)
{
    /// <summary>A mission with no spawner left that keeps bringing in enemies.</summary>
    public static readonly MissionSpawns None = new([]);

    /// <summary>A mission whose spawners can't be checked.</summary>
    public static readonly MissionSpawns Unknown = new((IReadOnlyList<string>?)null);
}

/// <summary>Whether a contract's mission fields a finite number of enemies, so its area can be made safe.</summary>
public static class EnemyForce
{
    /// <summary>
    ///     True when <paramref name="contract" />'s mission has no spawner left that keeps bringing in enemies; false while
    ///     one is, when the spawners are unknown, or when the contract's force isn't finite (<see cref="ContractForce.IsFinite" />).
    /// </summary>
    public static bool Finite(Contract contract, MissionSpawns spawns) =>
        contract.Force is not { IsFinite: false } && spawns.Ongoing is { Count: 0 };
}
