using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Debriefs;

/// <summary>The chances of losing units and items in a debrief.</summary>
/// <param name="RecoveryChanceCompleted">The chance that a totaled unit is recovered as a wreck when the contract was completed.</param>
/// <param name="RecoveryChanceFailed">The chance that a totaled unit is recovered as a wreck when the contract failed.</param>
/// <param name="WreckCondition">The condition a recovered wreck is left with, as a fraction of full.</param>
/// <param name="ItemSurvival">The chance that each item fitted to a totaled unit survives.</param>
/// <param name="SectionItemSurvival">The chance that each item on a section destroyed in the mission survives on a unit that came back.</param>
public sealed record LossRules(
    double RecoveryChanceCompleted,
    double RecoveryChanceFailed,
    double WreckCondition,
    double ItemSurvival,
    double SectionItemSurvival);

/// <summary>How salvage turns into units, and what completing a contract adds to it.</summary>
/// <param name="PiecesPerChassis">The chassis pieces that assemble a unit, for a chassis without its own number.</param>
/// <param name="ChassisPieces">The pieces that assemble a unit, by chassis identifier.</param>
/// <param name="StrippedCondition">The condition of a unit assembled from pieces, as a fraction of full.</param>
/// <param name="ContractReward">The loot table rolled once for each completed contract; its drop is granted outright.</param>
/// <param name="WreckPieces">The chassis pieces a destroyed enemy vehicle leaves in the salvage pool.</param>
public sealed record SalvageRules(
    int PiecesPerChassis,
    IReadOnlyDictionary<string, int> ChassisPieces,
    double StrippedCondition,
    IReadOnlyList<LootEntry> ContractReward,
    int WreckPieces)
{
    private readonly Dictionary<string, int> _pieces = new(ChassisPieces.ToDictionary(p => p.Key, p => p.Value), StringComparer.OrdinalIgnoreCase);

    /// <summary>The pieces that assemble a unit of <paramref name="chassis" />, at least one.</summary>
    public int PiecesFor(string chassis) => Math.Max(1, _pieces.TryGetValue(chassis, out var pieces) ? pieces : PiecesPerChassis);
}

/// <summary>Everything a debrief is resolved by.</summary>
/// <param name="Losses">The chances of losing units and items.</param>
/// <param name="Salvage">How salvage turns into units.</param>
/// <param name="Loot">What destroyed HIVE units drop.</param>
public sealed record DebriefRules(LossRules Losses, SalvageRules Salvage, LootTables Loot)
{
    /// <summary>The names, by the game's object name, of HIVE units without a core whose destruction counts as a kill.</summary>
    public IReadOnlyDictionary<string, string> CorelessUnits { get; init; } = new Dictionary<string, string>();

    /// <summary>The kill of the coreless unit with object name <paramref name="unit" />, or null when it isn't one of <see cref="CorelessUnits" />.</summary>
    public CoreKill? KillOf(string unit) => CorelessUnits.TryGetValue(unit, out var name) ? new CoreKill(name) : null;

    /// <summary>These rules with every loot entry, in the tables and in the contract reward, that requires an item <paramref name="content" /> lacks taken out.</summary>
    public DebriefRules Available(ContentCatalog content) =>
        this with { Salvage = Salvage with { ContractReward = LootTables.Available(Salvage.ContractReward, content) }, Loot = Loot.Available(content) };

    /// <summary>These rules with every loot entry, in the tables and in the contract reward, that drops an item <paramref name="excluded" /> names taken out.</summary>
    public DebriefRules WithoutItems(Func<string, bool> excluded) =>
        this with { Salvage = Salvage with { ContractReward = LootTables.Without(Salvage.ContractReward, excluded) }, Loot = Loot.Without(excluded) };
}
