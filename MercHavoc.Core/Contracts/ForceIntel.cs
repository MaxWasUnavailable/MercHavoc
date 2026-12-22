using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Factions;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     What the outfit's sensors tell of a contract's force, as rows of its sheet. Counts are given as one of a few fixed
///     ranges, so they are never exact, and units by their weight alone. Every row is true of the force as stored with the
///     contract, read against the catalogue of the faction that fields it.
/// </summary>
public static class ForceIntel
{
    /// <summary>The highest level.</summary>
    public const int MaxLevel = 3;

    private const string Enemies = "Enemies";
    private const string Heaviest = "Heaviest";
    private const string Reinforcements = "Reinforcements";
    private const string TheirHeaviest = "Their Heaviest";
    private const string Unknown = "Unknown";

    // The highest count of each range; the last range is open.
    private static readonly int[] RoughStrengths = [6, 12];
    private static readonly int[] Strengths = [4, 6, 9, 13];

    // The highest count of each range of reinforcements, which goes on in steps of the last.
    private static readonly int[] Totals = [4, 9, 15, 30];

    // By tier, from 1.
    private static readonly string[] Weights = ["Light", "Medium", "Heavy", "Elite"];

    /// <summary>
    ///     The rows for <paramref name="contract" /> at <paramref name="level" />, none at 0: the strength of the start at 1,
    ///     in narrower ranges and with its heaviest unit at 2, and what comes later with its heaviest unit at 3. While the
    ///     map's own spawning is in play the strength is unknown and nothing else is told. A count is unknown too, and has no
    ///     heaviest unit, when <paramref name="catalogue" />, that of the faction that fields the force, lacks one of its unit
    ///     groups. A duel has neither count: its strength is known, and nothing comes later.
    /// </summary>
    public static IReadOnlyList<SheetRow> Of(Contract contract, int level, IReadOnlyList<CatalogueUnit> catalogue)
    {
        if (level <= 0)
            return [];
        if (contract.Force is not { Ambient: false } force)
            return [new SheetRow(Enemies, Unknown)];

        var duel = contract.Type == ContractTemplate.DuelType;
        var rows = new List<SheetRow>();
        if (!duel)
            rows.Add(new SheetRow(Enemies, Known(force.Start, catalogue)
                ? Range(force.Start.Sum(s => Size(s, catalogue)), level == 1 ? RoughStrengths : Strengths)
                : Unknown));
        if (level >= 2)
            rows.AddRange(HeaviestOf(Heaviest, force.Start, catalogue));
        if (level < 3 || duel)
            return rows;

        var waves = Waves(force);
        rows.Add(new SheetRow(Reinforcements, Total(waves, catalogue)));
        rows.AddRange(HeaviestOf(TheirHeaviest, waves.Select(w => w.Spawn).ToList(), catalogue));
        return rows;
    }

    // What comes after the start, with how often it does, null for without end: every respawn, and the reinforcements in all
    // their firings.
    private static IReadOnlyList<(ForceSpawn Spawn, int? Times)> Waves(ContractForce force) =>
        force.Start.Where(s => s.Respawn != null).Select(s => (s, s.Respawn!.Times))
            .Concat(force.Reinforcements.Select(r => (r.Spawn, r.IsEndless ? null : r.Times * (1 + (r.Spawn.Respawn?.Times ?? 0)))))
            .ToList();

    private static string Total(IReadOnlyList<(ForceSpawn Spawn, int? Times)> waves, IReadOnlyList<CatalogueUnit> catalogue)
    {
        if (waves.Count == 0)
            return "None";
        if (waves.Any(w => w.Times == null))
            return "Endless";
        if (!Known(waves.Select(w => w.Spawn), catalogue))
            return Unknown;

        var count = waves.Sum(w => Size(w.Spawn, catalogue) * w.Times!.Value);
        var step = Totals[Totals.Length - 1];
        return $"Up to {(count > step ? (count + step - 1) / step * step : Totals.First(t => count <= t))}";
    }

    // None without units.
    private static IEnumerable<SheetRow> HeaviestOf(string name, IReadOnlyList<ForceSpawn> spawns, IReadOnlyList<CatalogueUnit> catalogue)
    {
        if (spawns.Count > 0 && Known(spawns, catalogue))
            yield return new SheetRow(name, Weights[spawns.SelectMany(s => s.Groups).Max(group => Unit(group, catalogue)!.UnitTier) - 1]);
    }

    private static string Range(long count, IReadOnlyList<int> highest)
    {
        var range = highest.TakeWhile(h => h < count).Count();
        return range == 0 ? $"Up to {highest[0]}"
            : range == highest.Count ? $"{highest[range - 1] + 1} or more"
            : $"{highest[range - 1] + 1} to {highest[range]}";
    }

    private static bool Known(IEnumerable<ForceSpawn> spawns, IReadOnlyList<CatalogueUnit> catalogue) =>
        spawns.SelectMany(s => s.Groups).All(group => Unit(group, catalogue) != null);

    private static long Size(ForceSpawn spawn, IReadOnlyList<CatalogueUnit> catalogue) =>
        (long)spawn.Count * spawn.Groups.Sum(group => Unit(group, catalogue)!.Units);

    private static CatalogueUnit? Unit(string group, IReadOnlyList<CatalogueUnit> catalogue) => catalogue.FirstOrDefault(unit => unit.Group == group);
}
