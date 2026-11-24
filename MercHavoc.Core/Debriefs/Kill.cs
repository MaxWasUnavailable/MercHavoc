using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Debriefs;

/// <summary>An enemy destroyed in a contract's mission, and the salvage it leaves.</summary>
/// <param name="Name">The name the enemy is shown by.</param>
public abstract record Kill(string Name)
{
    /// <summary>What the destroyed enemy leaves in the salvage pool of a completed contract, by <paramref name="rules" />.</summary>
    public abstract IEnumerable<Salvage> RollSalvage(DebriefRules rules, SeededRandom random);
}

/// <summary>A destroyed HIVE unit, which drops one entry of the loot table of its core name.</summary>
/// <param name="CoreName">The game's core name of the unit (of one without a core, its name in <see cref="DebriefRules.CorelessUnits" />), its loot table's key.</param>
public sealed record CoreKill(string CoreName) : Kill(CoreName)
{
    /// <inheritdoc />
    public override IEnumerable<Salvage> RollSalvage(DebriefRules rules, SeededRandom random) =>
        rules.Loot.Roll(CoreName, random) is { } drop ? [drop] : [];
}

/// <summary>A destroyed enemy-side player vehicle, salvaged from its wreck only, never from a loot table.</summary>
/// <param name="Name">The name the vehicle is shown by: its variant's or its chassis's.</param>
/// <param name="Wreck">The wreck, or null when the vehicle couldn't be read, which leaves nothing.</param>
public sealed record VehicleKill(string Name, VehicleWreck? Wreck) : Kill(Name)
{
    /// <summary>
    ///     The wreck's chassis pieces (<see cref="SalvageRules.WreckPieces" />), of its variant if it has one, then each of the wreck's items
    ///     (<see cref="VehicleWreck.Items" />) that survives its roll (<see cref="LossRules.ItemSurvival" />, as an item
    ///     fitted to a totaled unit of the outfit).
    /// </summary>
    public override IEnumerable<Salvage> RollSalvage(DebriefRules rules, SeededRandom random)
    {
        if (Wreck == null)
            return [];
        var pieces = Enumerable.Repeat(new Salvage(SalvageKind.ChassisPiece, Wreck.Chassis, Wreck.Variant), rules.Salvage.WreckPieces);
        var items = Wreck.Items.Where(_ => random.Chance(rules.Losses.ItemSurvival)).Select(item => new Salvage(SalvageKind.Item, item));
        return pieces.Concat(items).ToList();
    }
}

/// <summary>What is left of a destroyed enemy vehicle.</summary>
/// <param name="Chassis">The game's identifier of its chassis.</param>
/// <param name="Loadout">The loadout it fought with.</param>
/// <param name="Sections">Its weapon sections' condition; empty for a vehicle without sections.</param>
/// <param name="Variant">The id of the variant it was built as, or null for a plain chassis.</param>
public sealed record VehicleWreck(string Chassis, UnitLoadout Loadout, IReadOnlyList<SectionCondition> Sections, string? Variant = null)
{
    /// <summary>The items that can be salvaged: every fitted item but those on destroyed sections, once per item.</summary>
    public IEnumerable<string> Items =>
        Sections.Where(s => s.Destroyed).SelectMany(s => s.MountedItems)
            .Aggregate(Loadout, (loadout, lost) => loadout.Without(lost.Item, lost.Mount))
            .Items;
}
