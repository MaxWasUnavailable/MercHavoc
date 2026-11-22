using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Debriefs;

/// <summary>What a piece of salvage is.</summary>
public enum SalvageKind
{
    /// <summary>An item (equipment or module) that goes into stock.</summary>
    Item,

    /// <summary>A piece of a chassis, or of a variant of it; enough pieces of one kind assemble a stripped unit.</summary>
    ChassisPiece
}

/// <summary>One piece of salvage.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Id">The game's identifier of the item, or of the chassis for a chassis piece.</param>
/// <param name="Variant">For a chassis piece, the id of the variant it was salvaged from, or null for the base chassis; null for an item.</param>
public sealed record Salvage(SalvageKind Kind, string Id, string? Variant = null)
{
    /// <summary>What a chassis piece is of.</summary>
    public ChassisPiece Piece => new(Id, Variant);
}

/// <summary>A weighted entry of a loot table.</summary>
/// <param name="Drop">The salvage it drops, or null for nothing.</param>
/// <param name="Weight">Its weight against the table's other entries, at least 1.</param>
/// <param name="Requires">The modded items it needs (<see cref="ModRequirement" />); it is left out while one isn't installed; null for none.</param>
public sealed record LootEntry(Salvage? Drop, int Weight, IReadOnlyList<string>? Requires = null)
{
    /// <summary>The modded items it needs.</summary>
    public IReadOnlyList<string> Requires { get; init; } = Requires ?? [];
}

/// <summary>Loot tables by HIVE unit: each destroyed unit drops one entry of its table, picked by weight.</summary>
public sealed class LootTables
{
    /// <summary>Creates the tables, keyed by core name (ignoring case).</summary>
    public LootTables(IReadOnlyDictionary<string, IReadOnlyList<LootEntry>> tables) =>
        Tables = new Dictionary<string, IReadOnlyList<LootEntry>>(tables.ToDictionary(t => t.Key, t => t.Value), StringComparer.OrdinalIgnoreCase);

    /// <summary>The tables by core name.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<LootEntry>> Tables { get; }

    /// <summary>These tables without the entries that require an item <paramref name="content" /> lacks.</summary>
    public LootTables Available(ContentCatalog content) =>
        new(Tables.ToDictionary(t => t.Key, t => Available(t.Value, content)));

    /// <summary><paramref name="entries" /> without the ones that require an item <paramref name="content" /> lacks.</summary>
    public static IReadOnlyList<LootEntry> Available(IReadOnlyList<LootEntry> entries, ContentCatalog content) =>
        entries.Where(entry => content.Missing(entry.Requires).Count == 0).ToList();

    /// <summary>These tables without the entries that drop an item <paramref name="excluded" /> names.</summary>
    public LootTables Without(Func<string, bool> excluded) =>
        new(Tables.ToDictionary(t => t.Key, t => Without(t.Value, excluded)));

    /// <summary><paramref name="entries" /> without the ones that drop an item <paramref name="excluded" /> names.</summary>
    public static IReadOnlyList<LootEntry> Without(IReadOnlyList<LootEntry> entries, Func<string, bool> excluded) =>
        entries.Where(entry => entry.Drop is not { Kind: SalvageKind.Item } drop || !excluded(drop.Id)).ToList();

    /// <summary>True if <paramref name="enemy" /> has a table.</summary>
    public bool Has(string enemy) => Tables.ContainsKey(enemy);

    /// <summary>What a destroyed <paramref name="enemy" /> drops; null for nothing or an enemy without a table.</summary>
    public Salvage? Roll(string enemy, SeededRandom random) => Tables.TryGetValue(enemy, out var entries) ? Roll(entries, random) : null;

    /// <summary>One of <paramref name="entries" /> picked by weight; null for nothing or no entries.</summary>
    public static Salvage? Roll(IReadOnlyList<LootEntry> entries, SeededRandom random)
    {
        var total = entries.Sum(entry => entry.Weight);
        if (total <= 0)
            return null;

        var pick = random.Range(1, total);
        foreach (var entry in entries)
        {
            pick -= entry.Weight;
            if (pick <= 0)
                return entry.Drop;
        }

        return null;
    }
}
