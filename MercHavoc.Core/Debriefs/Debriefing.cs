using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Debriefs;

/// <summary>
///     Resolves a settled contract's debrief into the company, and closes it with the player's salvage picks. Rolls are
///     seeded from the contract's id, so the same contract resolves the same way.
/// </summary>
/// <remarks>
///     A totaled unit (the main unit when it was destroyed in the mission, whatever the ending, or when the mission
///     ended with it lost; a destroyed squadmate) is recovered as a wreck by the loss rules' chance, else lost; either
///     way each of its fitted items rolls for survival. A recovered wreck keeps the surviving items fitted; a lost unit's
///     surviving items go to stock. Every other unit rolls each item recorded on its destroyed sections and drops the
///     ones that fail from their mounts; the sections stay destroyed until repaired. A unit's locked items never roll: a
///     recovered wreck keeps them, a lost unit takes them with it, and a destroyed section keeps them for its repair to
///     restore. A deployed unit that came back takes
///     the hull health it had left as its condition, when known. Losing units never ends the outfit.
///     A completed contract rolls its reward, granted outright, and each destroyed enemy's salvage into the pool
///     (<see cref="Kill.RollSalvage" />: a HIVE unit's loot table, an enemy vehicle's wreck), from which the salvage share
///     sets the picks. Chassis pieces assemble stripped units as soon as there are enough.
/// </remarks>
public static class Debriefing
{
    /// <summary>
    ///     Resolves the debrief of <paramref name="record" /> into <paramref name="company" /> and makes it the company's
    ///     debrief, replacing an earlier one. Returns the company's debrief unchanged if it already is this contract's.
    ///     Every roll is made before the company changes. Units assembled from chassis pieces are named by
    ///     <paramref name="chassisName" />.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    public static Debrief Resolve(Company company, ContractRecord record, MissionOutcome outcome, DebriefRules rules, Func<string, string> chassisName)
    {
        if (company.Debrief is { } existing && existing.ContractId == record.ContractId)
            return existing;
        company.RequireRunning();

        var random = SeededRandom.From(record.ContractId);
        var rolls = RollUnits(company, record, outcome, rules.Losses, random);

        var rewards = new List<Salvage>();
        var pool = new List<Salvage>();
        var picks = 0;
        if (record.Success)
        {
            if (LootTables.Roll(rules.Salvage.ContractReward, random) is { } reward)
                rewards.Add(reward);
            pool.AddRange(outcome.Kills.SelectMany(kill => kill.RollSalvage(rules, random)));
            picks = Math.Min(pool.Count, (int)Math.Round(pool.Count * outcome.SalvageSharePercent / 100.0, MidpointRounding.AwayFromZero));
        }

        var fates = rolls.Select(roll => roll.Apply(company)).ToList();
        var assembled = rewards.SelectMany(salvage => Grant(company, salvage, rules.Salvage, chassisName)).ToList();
        var debrief = new Debrief(record.ContractId, record.Name, record.EmployerName, record.Ending, record.Date, record.Pay, record.StandingChange,
            fates, outcome.Kills.Select(kill => kill.Name).ToList(), rewards, pool, picks, [], assembled, false, record.Bonus);
        company.Debrief = debrief;
        return debrief;
    }

    /// <summary>
    ///     What <see cref="Resolve" /> would make of the units of <paramref name="company" /> for <paramref name="record" />:
    ///     the deployed units first, then any other unit with items at risk. The company doesn't change.
    /// </summary>
    public static IReadOnlyList<UnitFate> Preview(Company company, ContractRecord record, MissionOutcome outcome, LossRules losses) =>
        RollUnits(company, record, outcome, losses, SeededRandom.From(record.ContractId)).Select(roll => roll.Fate).ToList();

    /// <summary>
    ///     Claims the salvage at <paramref name="picks" /> (indexes in the pool) and closes the company's debrief. Units
    ///     assembled from chassis pieces are named by <paramref name="chassisName" />. Without <paramref name="rules" />,
    ///     only picks without chassis pieces can be claimed, so a debrief can always be closed.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, there is no open debrief, the picks are more than allowed or not in the pool, or a chassis
    ///     piece is picked without salvage rules; nothing changes.
    /// </exception>
    public static Debrief Close(Company company, IReadOnlyCollection<int> picks, SalvageRules? rules, Func<string, string> chassisName)
    {
        company.RequireRunning();
        var debrief = company.Debrief is { Closed: false } open ? open : throw new InvalidOperationException("There is no open debrief.");
        var claimed = picks.Distinct().OrderBy(i => i).ToList();
        if (claimed.Count > debrief.Picks)
            throw new InvalidOperationException($"The salvage share allows {debrief.Picks} pick{(debrief.Picks == 1 ? "" : "s")}, not {claimed.Count}.");
        if (claimed.Any(i => i < 0 || i >= debrief.SalvagePool.Count))
            throw new InvalidOperationException($"Pick salvage from 0 to {debrief.SalvagePool.Count - 1}.");
        if (rules == null && claimed.Any(i => debrief.SalvagePool[i].Kind == SalvageKind.ChassisPiece))
            throw new InvalidOperationException("Chassis pieces can't be claimed while the salvage rules are unavailable; see the log.");

        var assembled = claimed.SelectMany(i => Grant(company, debrief.SalvagePool[i], rules, chassisName)).ToList();
        company.Debrief = debrief with { Claimed = claimed, Assembled = debrief.Assembled.Concat(assembled).ToList(), Closed = true };
        return company.Debrief;
    }

    /// <summary>True if <paramref name="unit" /> has items on destroyed sections that haven't rolled for survival yet.</summary>
    public static bool HasItemsAtRisk(UnitInstance unit) => unit.Sections.Any(s => s.Items.Count > 0);

    /// <summary>
    ///     Rolls the items on the destroyed sections of the unit <paramref name="unitId" /> that no debrief has rolled,
    ///     as a debrief would, seeded from the unit and today's date. Returns the items lost.
    /// </summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public static IReadOnlyList<string> RollItemsAtRisk(Company company, int unitId, LossRules losses)
    {
        var unit = company.Unit(unitId);
        var fate = RollSections(unit, losses, SeededRandom.From($"unit {unitId} on day {company.Date.Day}")).Apply(company);
        return fate.ItemsLost;
    }

    // The rolls for each deployed unit, then for every other unit with items at risk; the first rolls of a debrief.
    private static List<UnitRoll> RollUnits(Company company, ContractRecord record, MissionOutcome outcome, LossRules losses, SeededRandom random)
    {
        var recoveryChance = record.Success ? losses.RecoveryChanceCompleted : losses.RecoveryChanceFailed;
        var deployed = new List<(int UnitId, bool Totaled, double? Hull)>();
        if (outcome.MainUnitId is { } main)
            deployed.Add((main, outcome.MainUnitDestroyed || record.Ending == ContractEnding.UnitLost, outcome.MainUnitHull));
        deployed.AddRange(outcome.Squadmates.Select(l => (l.UnitId, l.Destroyed, (double?)l.Health)));

        var rolls = new List<UnitRoll>();
        foreach (var (unitId, totaled, hull) in deployed)
            if (company.Units.FirstOrDefault(u => u.Id == unitId) is { } unit && rolls.All(r => r.Unit != unit))
                rolls.Add(totaled ? RollTotaled(unit, recoveryChance, losses, random) : RollSections(unit, losses, random) with { Hull = hull });
        foreach (var unit in company.Units.Where(u => rolls.All(r => r.Unit != u) && HasItemsAtRisk(u)).ToList())
            rolls.Add(RollSections(unit, losses, random));
        return rolls;
    }

    // Locked items don't roll: a recovered wreck keeps them, and a lost unit takes them with it.
    private static UnitRoll RollTotaled(UnitInstance unit, double recoveryChance, LossRules losses, SeededRandom random)
    {
        var recovered = random.Chance(recoveryChance);
        var locked = unit.Changes.Locked;
        var items = unit.Loadout.Weapons.Where(w => !locked.Weapons.Contains(w)).Select(w => (w.Item, (int?)w.Mount))
            .Concat(unit.Changes.Unlocked(unit.Loadout with { Weapons = [] }).Select(item => (item, (int?)null)));
        var (lost, kept) = Roll(items, losses.ItemSurvival, random);
        return new UnitRoll(unit, recovered ? UnitFateKind.Recovered : UnitFateKind.Lost, lost, kept, losses.WreckCondition);
    }

    // Locked items on destroyed sections don't roll; they wait for the section's repair.
    private static UnitRoll RollSections(UnitInstance unit, LossRules losses, SeededRandom random)
    {
        var (lost, kept) = Roll(unit.Sections.SelectMany(s => s.MountedItems).Where(i => !unit.Changes.LocksWeapon(i.Item, i.Mount)),
            losses.SectionItemSurvival, random);
        return new UnitRoll(unit, UnitFateKind.Returned, lost, kept, 0);
    }

    private static (List<(string Item, int? Mount)> Lost, List<string> Kept) Roll(IEnumerable<(string Item, int? Mount)> items, double survival,
        SeededRandom random)
    {
        var lost = new List<(string Item, int? Mount)>();
        var kept = new List<string>();
        foreach (var item in items)
        {
            if (random.Chance(survival))
                kept.Add(item.Item);
            else
                lost.Add(item);
        }

        return (lost, kept);
    }

    // Puts salvage into the outfit: an item into stock, a chassis piece towards a unit; returns the units assembled.
    private static IEnumerable<string> Grant(Company company, Salvage salvage, SalvageRules? rules, Func<string, string> chassisName)
    {
        if (salvage.Kind == SalvageKind.Item)
        {
            company.Stock.Add(salvage.Id, 1);
            return [];
        }

        return company.AddChassisPieces(salvage.Id, 1, rules!, chassisName).Select(unit => unit.ToString()).ToList();
    }

    // What the rolls decided for one unit, applied to the company only once every roll is made. Hull is the health a
    // unit that came back had left, if known.
    private sealed record UnitRoll(UnitInstance Unit, UnitFateKind Kind, List<(string Item, int? Mount)> Lost, List<string> Kept, double WreckCondition)
    {
        public double? Hull { get; init; }

        public UnitFate Fate => new(Unit.Id, Unit.Name, Kind, Lost.Select(item => item.Item).ToList(), Kept);

        public UnitFate Apply(Company company)
        {
            var fate = Fate;
            if (Kind == UnitFateKind.Lost)
            {
                company.LoseUnit(Unit.Id);
                foreach (var item in Kept)
                    company.Stock.Add(item, 1);
                return fate;
            }

            foreach (var (item, mount) in Lost)
                Unit.Loadout = Unit.Loadout.Without(item, mount, Unit.Changes.Locked);
            Unit.Sections = Unit.Sections
                .Select(s => s.Items.Count == 0 ? s : s.Rolled(s.MountedItems.Where(i => Unit.Changes.LocksWeapon(i.Item, i.Mount)).Select(i => i.Item).ToList()))
                .ToList();
            if (Kind == UnitFateKind.Recovered)
                company.Wreck(Unit.Id, WreckCondition);
            else if (Hull is { } hull)
                company.RecordHull(Unit.Id, hull);
            return fate;
        }
    }
}
