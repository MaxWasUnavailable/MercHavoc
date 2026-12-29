using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Reputations;

namespace MercHavoc.Core.Forces;

/// <summary>
///     Generates a contract's force from a recipe and the target faction's catalogue, seeded. The start spends the
///     difficulty's budget (<see cref="ForceBudget" />) and each reinforcement firing its share on top. A spawn picks one
///     of its patterns open at the difficulty and fills it slot by slot: a tier from the difficulty's mix unless the slot
///     names one, capped at the ceiling and stepping to the nearest tier the faction has for the slot's roles, then a unit of
///     that tier picked evenly; a slot that is the same takes the unit of the slot before it. Against a faction that fields
///     variants the band's variant ceiling caps every slot but those that take the lowest tier and those that name a tier in
///     a recipe the contract's template names. Under a band's start unit cap or variant ceiling, the start is strengthened
///     up to the threat the generation's first start drawn without them spends, from the same point of the sequence: units
///     are swapped for costlier ones of their slots' roles within the caps. A squad over its share, or over
///     the units one spawn may field, drops its optional slots, then swaps a unit for a cheaper or smaller one of the same
///     roles, with the slots that are the same as it. It is copied as often as its share buys, within the guardrails. A
///     draw whose start the faction can't fill, that fields fewer than the minimum units or no target, or that can't fill a
///     reinforcement it requires (<see cref="RecipeSpawn.Required" />), is drawn again, up to 20 times, then gives no
///     force; a reinforcement that isn't required and can't be filled is left out. The faction's force size
///     (<see cref="Faction.ForceSize" />) scales the budget, the band's start unit cap and the caps on start squads and on a
///     firing's units, unless the recipe fields an exact number of units; the most units any start may field stay as they are.
/// </summary>
public sealed class ForceGenerator(ForceRecipes recipes)
{
    // Draws of a force before giving up on it.
    private const int Attempts = 20;

    // The fixed seeds CanField draws with.
    private const int ProbeSeeds = 8;

    private readonly Dictionary<(ForceRecipe, Faction, int, bool), bool> _fieldable = new();
    private readonly Dictionary<(AllyTerms, Faction, int), bool> _sendable = new();

    /// <summary>The recipe content it generates from.</summary>
    public ForceRecipes Recipes { get; } = recipes;

    /// <summary>
    ///     The force of <paramref name="recipe" /> fielded by <paramref name="faction" /> at <paramref name="difficulty" />,
    ///     drawn from <paramref name="random" />; null when the faction's catalogue can't field it. <paramref name="named" /> is
///     true when the contract's template names the recipe, so its slots that name a tier take it.
    /// </summary>
        public ContractForce? Generate(ForceRecipe recipe, Faction faction, int difficulty, SeededRandom random, bool named = false)
    {
        var context = NewContext(faction, difficulty, random, recipe.StartUnits == null ? faction.ForceSize.At(difficulty) : 1, recipe.BudgetFactor, named);
        var start = recipe.Start.Where(s => Applies(s, difficulty, random)).ToList();
        var reinforcements = recipe.Reinforcements.Where(r => Applies(r.Spawn, difficulty, random)).ToList();
        var uncapped = new Uncapped();
        return Enumerable.Range(0, Attempts).Select(_ => Draw(recipe, start, reinforcements, context, uncapped)).FirstOrDefault(f => f != null);
    }

    /// <summary>
    ///     True when <paramref name="faction" />'s catalogue fields <paramref name="recipe" /> at
    ///     <paramref name="difficulty" />: one of a few fixed seeds generates a force of it.
    /// </summary>
    public bool CanField(ForceRecipe recipe, Faction faction, int difficulty, bool named = false)
    {
        var key = (recipe, faction, difficulty, named);
        if (!_fieldable.TryGetValue(key, out var fieldable))
            _fieldable[key] = fieldable = Enumerable.Range(0, ProbeSeeds).Any(seed => Generate(recipe, faction, difficulty, new SeededRandom(seed), named) != null);
        return fieldable;
    }

    /// <summary>
    ///     What <paramref name="faction" /> sends on top of a contract's force at <paramref name="difficulty" /> by its
    ///     <paramref name="hostility" />, drawn from <paramref name="random" />; a spawn its catalogue can't fill is left out.
    /// </summary>
    public IReadOnlyList<ForceReinforcement> HostilitySpawns(Hostility hostility, Faction faction, int difficulty, SeededRandom random) =>
        Recipes.Hostility
            .Where(h => h.Levels.Contains(hostility))
            .Select(h => Reinforcement(h.Reinforcement, faction, difficulty, random))
            .OfType<ForceReinforcement>()
            .ToList();

    /// <summary>
    ///     <paramref name="reinforcement" /> as <paramref name="faction" /> fields it at <paramref name="difficulty" />, drawn
    ///     from <paramref name="random" />; null when it isn't part of a force there or the catalogue can't fill it.
    /// </summary>
    public ForceReinforcement? Reinforcement(RecipeReinforcement reinforcement, Faction faction, int difficulty, SeededRandom random) =>
        Applies(reinforcement.Spawn, difficulty, random)
            ? Reinforcement(reinforcement, NewContext(faction, difficulty, random, faction.ForceSize.At(difficulty)))
            : null;

    /// <summary>
    ///     The variants of the vehicles <paramref name="faction" /> sends to fight beside the outfit by <paramref name="terms" />
    ///     at <paramref name="difficulty" />, drawn from <paramref name="random" />: as many as drawn while their share of the
    ///     budget pays for them, down to the fewest; null when its catalogue can't field that many.
    /// </summary>
    public IReadOnlyList<string>? Allies(AllyTerms terms, Faction faction, int difficulty, SeededRandom random) =>
        Enumerable.Range(0, Attempts).Select(_ => DrawAllies(terms, faction, difficulty, random)).FirstOrDefault(a => a != null);

    /// <summary>True when <paramref name="faction" />'s catalogue fields allies by <paramref name="terms" /> at <paramref name="difficulty" />.</summary>
    public bool CanSend(AllyTerms terms, Faction faction, int difficulty)
    {
        var key = (terms, faction, difficulty);
        if (!_sendable.TryGetValue(key, out var sendable))
            _sendable[key] = sendable = Allies(terms, faction, difficulty, new SeededRandom(difficulty)) != null;
        return sendable;
    }

    private IReadOnlyList<string>? DrawAllies(AllyTerms terms, Faction faction, int difficulty, SeededRandom random)
    {
        var vehicles = faction with { Units = faction.Units.Where(u => u is { Variant: not null, Units: 1 }).ToList() };
        var context = NewContext(vehicles, difficulty, random, 1);
        var slots = AllySlots.Take(random.Range(terms.Count.Min, terms.Count.Max))
            .Select((roles, i) => new SquadSlot(roles, SlotTier.Drawn, i >= terms.Count.Min)).ToList();
        return FillPattern(new SquadPattern("allies", slots), context.Budget * terms.Share, slots.Count, new Dictionary<string, int>(), context)
            ?.Units.Select(u => u.Variant!).ToList();
    }

    // The roles of the vehicles a faction sends as allies, in the order they are taken.
    private static readonly IReadOnlyList<IReadOnlyList<string>> AllySlots = [["line"], ["line", "assault"], ["fire-support", "line"], ["line", "scout"]];

    // What a force of the size is generated by: the difficulty's band, and its budget at the size times the recipe's factor on it.
    private Context NewContext(Faction faction, int difficulty, SeededRandom random, double size, double budgetFactor = 1, bool named = false) =>
        new(faction, Recipes.Band(difficulty), difficulty, random, named, size, Context.Scaled(Recipes.Budget.At(difficulty), size) * budgetFactor);

    // One draw of the force with its conditional spawns settled; null when it falls short of the guardrails. Under the
    // band's caps the start is also drawn without them, from a copy of the sequence, until a draw fields one, and the capped
    // start is strengthened up to that start's threat.
    private ContractForce? Draw(ForceRecipe recipe, IReadOnlyList<RecipeSpawn> spawns, IReadOnlyList<RecipeReinforcement> reinforcements, Context context,
        Uncapped uncapped)
    {
        var budget = context.Budget;
        var limits = Recipes.Guardrails;
        int? bandCap = recipe.StartUnits == null && context.Band.MaxStartUnits is { } cap ? context.Scaled(cap) : null;
        var maxUnits = Math.Min(recipe.StartUnits ?? bandCap ?? limits.MaxStartUnits, limits.MaxStartUnits);
        var capped = bandCap != null || context.VariantCapped;
        if (capped && uncapped.Threat == null &&
            Start(spawns, budget, recipe.StartUnits ?? limits.MaxStartUnits,
                context with { Band = context.Band with { MaxStartUnits = null, VariantCeiling = null }, Random = context.Random.Copy() }) is { } free &&
            Fields(recipe, free))
            uncapped.Threat = free.Sum(s => s.Copies * s.Squad.Threat);
        var start = Start(spawns, budget, maxUnits, context);
        if (start == null || !Fields(recipe, start))
            return null;
        if (capped && uncapped.Threat is { } threat)
            start = Strengthen(start, threat, recipe.StartUnits ?? limits.MinStartUnits, maxUnits, context with { Random = context.Random.Copy() });

        var fielded = new List<ForceReinforcement>();
        foreach (var reinforcement in reinforcements)
        {
            if (Reinforcement(reinforcement, context) is { } filled)
                fielded.Add(filled);
            else if (reinforcement.Spawn.Required(context.Difficulty))
                return null;
        }

        if (start.Count == 0 && fielded.Count == 0)
            return null;
        var origin = new ForceOrigin(recipe.Id, recipe.Label, start.Sum(s => s.Copies), start.Sum(s => s.Copies * s.Squad.UnitCount),
            start.Sum(s => s.Copies * s.Squad.Threat));
        return new ContractForce(recipe.Id, context.Faction.Id, recipe.Ambient, start.Select(s => ToSpawn(s.Spawn, s.Squad, s.Copies)).ToList(), fielded, origin);
    }

    // The reinforcement as its share fills it per firing; null when the faction can't.
    private ForceReinforcement? Reinforcement(RecipeReinforcement reinforcement, Context context)
    {
        var share = context.Budget * reinforcement.Spawn.Share;
        var maxUnits = context.Scaled(Recipes.Guardrails.MaxFiringUnits);
        var firing = new Dictionary<string, int>();
        var squad = Fill(reinforcement.Spawn, share, maxUnits, firing, context);
        var copies = squad == null ? 0 : Copies(squad, share, firing, int.MaxValue, maxUnits, reinforcement.Spawn);
        return copies == 0
            ? null
            : new ForceReinforcement(ToSpawn(reinforcement.Spawn, squad!, copies), reinforcement.When,
                Times(reinforcement.Times, context.Difficulty, context.Random), reinforcement.DelaySeconds, reinforcement.Notice);
    }

    // True when the start is one the recipe fields: an ambient one, or one of the right size with a target.
    private bool Fields(ForceRecipe recipe, List<(RecipeSpawn Spawn, Squad Squad, int Copies)> start) =>
        recipe.Ambient || (StartSizeFits(recipe, start.Sum(s => s.Copies * s.Squad.UnitCount)) && start.Any(s => s.Spawn.Target));

    private bool StartSizeFits(ForceRecipe recipe, int units) =>
        recipe.StartUnits is { } exact ? units == exact : units >= Recipes.Guardrails.MinStartUnits;

    // The start's squads and copies within maxUnits: each spawn's squad filled first, then copied as its share buys, keeping
    // one copy of every later squad within the caps; null when a spawn that isn't optional can't be fielded.
    private List<(RecipeSpawn Spawn, Squad Squad, int Copies)>? Start(IReadOnlyList<RecipeSpawn> spawns, double budget, int maxUnits, Context context)
    {
        var limits = Recipes.Guardrails;
        var maxSquads = context.Scaled(limits.MaxStartSquads);
        var used = new Dictionary<string, int>();
        var filled = new List<(RecipeSpawn Spawn, Squad Squad)>();
        foreach (var spawn in spawns)
        {
            if (Fill(spawn, budget * spawn.Share, Math.Min(maxUnits, limits.MaxStartUnits), used, context) is { } squad)
            {
                filled.Add((spawn, squad));
                Count(used, squad, 1);
            }
            else if (!spawn.Optional)
                return null;
        }

        var start = new List<(RecipeSpawn Spawn, Squad Squad, int Copies)>();
        int squads = 0, units = 0;
        foreach (var (index, (spawn, squad)) in filled.Select((f, i) => (i, f)))
        {
            var later = filled.Skip(index + 1).ToList();
            Count(used, squad, -1);
            var copies = Copies(squad, budget * spawn.Share, used, maxSquads - squads - later.Count,
                Math.Min(maxUnits, limits.MaxStartUnits) - units - later.Sum(l => l.Squad.UnitCount), spawn);
            if (copies == 0)
            {
                if (spawn.Optional)
                    continue;
                return null;
            }

            start.Add((spawn, squad, copies));
            Count(used, squad, copies);
            squads += copies;
            units += copies * squad.UnitCount;
        }

        return start;
    }

    private static void Count(Dictionary<string, int> used, Squad squad, int copies)
    {
        foreach (var unit in squad.Units)
            used[unit.Id] = (used.TryGetValue(unit.Id, out var n) ? n : 0) + copies;
    }

    private static bool Applies(RecipeSpawn spawn, int difficulty, SeededRandom random) =>
        difficulty >= spawn.MinDifficulty && (spawn.Chance >= 1 || random.Chance(spawn.Chance));

    private Squad? Fill(RecipeSpawn spawn, double share, int maxUnits, IReadOnlyDictionary<string, int> used, Context context)
    {
        if (spawn.SquadTag != null)
        {
            var tagged = TaggedSquads(spawn.SquadTag, context, used).Where(s => s.Threat <= share && s.UnitCount <= maxUnits).ToList();
            return tagged.Count == 0 ? null : context.Random.Pick(tagged);
        }

        var options = spawn.Patterns.Select(Recipes.Pattern).OfType<SquadPattern>().Where(p => p.MinDifficulty <= context.Difficulty).ToList();
        while (options.Count > 0)
        {
            var pattern = context.Random.Pick(options);
            options.Remove(pattern);
            if (FillPattern(pattern, share, maxUnits, used, context) is { } squad)
                return squad;
        }

        return null;
    }

    private static IEnumerable<Squad> TaggedSquads(string tag, Context context, IReadOnlyDictionary<string, int> used) =>
        context.Faction.Squads
            .Where(s => s.Tags.Contains(tag))
            .Select(s => new Squad(s.Id, s.Units.Select(id => context.Faction.Unit(id)!).ToList()))
            .Where(s => s.Units.All(u => u.MinDifficulty <= context.Difficulty && u.Tier <= context.Ceiling(SlotTier.Drawn)) &&
                        s.Units.GroupBy(u => u).All(g => Room(g.Key, used) >= g.Count()));

    // Fills the pattern's slots, then brings the squad within its share and unit limit: optional slots go first, then
    // units are swapped for cheaper (or, over the unit limit, smaller) ones that are no larger (or no costlier).
    private static Squad? FillPattern(SquadPattern pattern, double share, int maxUnits, IReadOnlyDictionary<string, int> used, Context context)
    {
        var picks = new List<Pick>();
        var slots = pattern.Slots.Where(s => s.MinDifficulty <= context.Difficulty).ToList();
        for (var i = 0; i < slots.Count; i++)
        {
            var taken = With(used, picks.Select(p => p.Unit));
            var run = slots[i].Same ? picks.Last().Run : i;
            var needed = 1 + slots.Skip(i + 1).TakeWhile(s => s.Same).Count(s => !s.Optional);
            var unit = !slots[i].Same ? PickUnit(slots[i], context, taken, needed)
                : Room(picks.Last().Unit, taken) > 0 ? picks.Last().Unit
                : null;
            if (unit != null)
                picks.Add(new Pick(slots[i], unit, run));
            else if (!slots[i].Optional)
                return null;
        }

        while (true)
        {
            var overShare = picks.Sum(p => p.Unit.Threat) > share;
            var overUnits = picks.Sum(p => p.Unit.Units) > maxUnits;
            if (!overShare && !overUnits)
                return new Squad(pattern.Id, picks.Select(p => p.Unit).ToList())
                {
                    Tags = picks.Any(p => p.Slot.Tag != null) ? picks.Select(p => p.Slot.Tag).ToList() : null,
                    Picks = picks
                };

            Func<CatalogueUnit, int> size = overShare ? u => u.Threat : u => u.Units;
            Func<CatalogueUnit, int> other = overShare ? u => u.Units : u => u.Threat;
            var optional = picks.Where(p => p.Slot.Optional).OrderByDescending(p => size(p.Unit)).ToList();
            if (optional.Count > 0)
                picks.Remove(optional[0]);
            else if (!Swap(picks, size, other, used, context))
                return null;
        }
    }

    // Swaps the unit largest by size that has a smaller one of its slot's roles, at or below its tier and no larger by
    // other, for one of the highest such tier, in all the slots that are the same as its.
    private static bool Swap(List<Pick> picks, Func<CatalogueUnit, int> size, Func<CatalogueUnit, int> other,
        IReadOnlyDictionary<string, int> used, Context context)
    {
        foreach (var index in Enumerable.Range(0, picks.Count).OrderByDescending(i => size(picks[i].Unit)).ToList())
        {
            var unit = picks[index].Unit;
            var run = picks.Where(p => p.Run == picks[index].Run).ToList();
            var others = picks.Where(p => p.Run != picks[index].Run).Select(p => p.Unit);
            var smaller = Candidates(run[0].Slot.Roles, unit.Tier, context, With(used, others), run.Count)
                .Where(u => size(u) < size(unit) && other(u) <= other(unit)).ToList();
            if (smaller.Count == 0)
                continue;
            var tier = smaller.Max(u => u.Tier);
            var swapped = context.Random.Pick(smaller.Where(u => u.Tier == tier).ToList());
            foreach (var pick in run)
                picks[picks.IndexOf(pick)] = pick with { Unit = swapped };
            return true;
        }

        return false;
    }

    // Swaps units of the start for costlier ones of their slot's roles while its threat stays within the threat and its
    // units within the bounds (or no further below the minimum): a slot that draws its tier up to the tier it may field, one
    // that names a tier within that tier, a run of same slots in every copy of its squad as one; slots that take the lowest
    // tier, and squads of a faction's line-ups, keep their units. Each swap is picked evenly among those that fit.
    private static List<(RecipeSpawn Spawn, Squad Squad, int Copies)> Strengthen(List<(RecipeSpawn Spawn, Squad Squad, int Copies)> start, int threat,
        int minUnits, int maxUnits, Context context)
    {
        while (true)
        {
            var fielded = start.SelectMany(s => s.Squad.Units.SelectMany(u => Enumerable.Repeat(u, s.Copies))).ToList();
            var total = fielded.Sum(u => u.Threat);
            var units = fielded.Sum(u => u.Units);
            var used = fielded.GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.Count());
            var swaps = (
                from index in Enumerable.Range(0, start.Count)
                let picks = start[index].Squad.Picks
                where picks != null
                from run in picks.GroupBy(p => p.Run)
                let slot = run.First().Slot
                where slot.Tier.Kind != SlotTierKind.Low
                let unit = run.First().Unit
                let count = run.Count() * start[index].Copies
                from better in Candidates(slot.Roles, context.Ceiling(slot.Tier), context, used, count)
                let after = units + count * (better.Units - unit.Units)
                where better.Threat > unit.Threat && (slot.Tier.Kind == SlotTierKind.Drawn || better.Tier == unit.Tier) &&
                      total + count * (better.Threat - unit.Threat) <= threat && after >= Math.Min(minUnits, units) && after <= maxUnits
                select (Index: index, Run: run.Key, Unit: better)).ToList();
            if (swaps.Count == 0)
                return start;

            var swap = context.Random.Pick(swaps);
            var (spawn, squad, copies) = start[swap.Index];
            var swapped = squad.Picks!.Select(p => p.Run == swap.Run ? p with { Unit = swap.Unit } : p).ToList();
            start[swap.Index] = (spawn, new Squad(squad.Id, swapped.Select(p => p.Unit).ToList()) { Tags = squad.Tags, Picks = swapped }, copies);
        }
    }

    private static CatalogueUnit? PickUnit(SquadSlot slot, Context context, IReadOnlyDictionary<string, int> used, int needed)
    {
        var ceiling = context.Ceiling(slot.Tier);
        var candidates = Candidates(slot.Roles, ceiling, context, used, needed).ToList();
        if (candidates.Count == 0)
            return null;

        var target = slot.Tier.Kind switch
        {
            SlotTierKind.Exact => Math.Min(slot.Tier.Value, ceiling),
            SlotTierKind.Low => 1,
            SlotTierKind.Ceiling => ceiling,
            _ => Math.Min(DrawTier(context, context.Band.Ceiling), ceiling)
        };
        var order = Enumerable.Range(1, target).Reverse().Concat(Enumerable.Range(target + 1, Math.Max(0, ceiling - target)));
        if (slot.Tier.Kind == SlotTierKind.Low)
            order = Enumerable.Range(1, ceiling);
        var tier = order.First(t => candidates.Any(u => u.Tier == t));
        return context.Random.Pick(candidates.Where(u => u.Tier == tier).ToList());
    }

    private static int DrawTier(Context context, int ceiling)
    {
        var weights = context.Band.Mix.Where(m => m.Key <= ceiling && m.Value > 0).OrderBy(m => m.Key).ToList();
        return context.Random.PickWeighted(weights, m => m.Value).Key;
    }

    private static IEnumerable<CatalogueUnit> Candidates(IReadOnlyList<string> roles, int maxTier, Context context, IReadOnlyDictionary<string, int> used,
        int needed) =>
        context.Faction.Units.Where(u => u.Tier <= maxTier && u.MinDifficulty <= context.Difficulty && u.Roles.Any(roles.Contains) && Room(u, used) >= needed);

    // How many more of the unit fit under its maxPerForce.
    private static int Room(CatalogueUnit unit, IReadOnlyDictionary<string, int> used) =>
        unit.MaxPerForce is { } max ? max - (used.TryGetValue(unit.Id, out var n) ? n : 0) : int.MaxValue;

    private static IReadOnlyDictionary<string, int> With(IReadOnlyDictionary<string, int> used, IEnumerable<CatalogueUnit> more)
    {
        var counts = used.ToDictionary(p => p.Key, p => p.Value);
        foreach (var unit in more)
            counts[unit.Id] = counts.TryGetValue(unit.Id, out var n) ? n + 1 : 1;
        return counts;
    }

    private int Copies(Squad squad, double share, IReadOnlyDictionary<string, int> used, int maxSquads, int maxUnits, RecipeSpawn spawn)
    {
        var copies = Math.Min((int)Math.Floor(share / squad.Threat), Math.Min(maxSquads, maxUnits / squad.UnitCount));
        copies = Math.Min(copies, spawn.MaxCopies ?? int.MaxValue);
        if (spawn.Entry == ForceEntry.Pod)
            copies = Math.Min(copies, Recipes.Guardrails.MaxPodCopies);
        foreach (var group in squad.Units.GroupBy(u => u).Where(g => g.Key.MaxPerForce != null))
            copies = Math.Min(copies, Room(group.Key, used) / group.Count());
        return Math.Max(copies, 0);
    }

    private static ForceSpawn ToSpawn(RecipeSpawn spawn, Squad squad, int copies) =>
        new(squad.Id, squad.Units.Select(u => u.Group).ToList(), copies, spawn.At, spawn.Order, spawn.Respawn, spawn.Target, spawn.Entry, spawn.Tag, spawn.Speed)
        {
            GroupTags = squad.Tags,
            OnContact = spawn.OnContact,
            Column = spawn.Column
        };

    // Scaled from the minimum at difficulty 1 to the maximum at 10, a fraction rounded up with that probability; null for without end.
    private static int? Times(IntRange? times, int difficulty, SeededRandom random)
    {
        if (times == null)
            return null;
        var scaled = times.Min + (times.Max - times.Min) * (Math.Clamp(difficulty, 1, 10) - 1) / 9.0;
        var whole = (int)Math.Floor(scaled);
        return whole + (scaled > whole && random.Chance(scaled - whole) ? 1 : 0);
    }

    // Named: the contract's template names the recipe. Size: the faction's force size, 1 for a force of an exact size and for
    // allies. Budget: the threat its spawns take their shares of, at that size.
    private sealed record Context(Faction Faction, DifficultyBand Band, int Difficulty, SeededRandom Random, bool Named, double Size, double Budget)
    {
        // A cap on units or squads at the force's size.
        public int Scaled(int amount) => Scaled(amount, Size);

        // The budget or a cap at the size.
        public static int Scaled(int amount, double size) => (int)Math.Round(amount * size, MidpointRounding.AwayFromZero);

        // True when the band's variant ceiling holds against the faction.
        public bool VariantCapped => Faction.FieldsVariants && Band.VariantCeiling != null;

        // The highest tier a slot of the tier fields: the band's ceiling, against a faction that fields variants its variant
        // ceiling, but in slots that take the lowest tier the faction has and slots that name a tier of a named recipe.
        public int Ceiling(SlotTier tier) =>
            Faction.FieldsVariants && Band.VariantCeiling is { } variant && tier.Kind != SlotTierKind.Low &&
            !(Named && tier.Kind is SlotTierKind.Exact or SlotTierKind.Ceiling)
                ? variant
                : Band.Ceiling;
    }

    // The threat of the start a generation fields without the band's caps, once a draw has fielded one.
    private sealed class Uncapped
    {
        public int? Threat { get; set; }
    }

    // A slot's unit; the slots of a run, the first by its index, have the same one.
    private sealed record Pick(SquadSlot Slot, CatalogueUnit Unit, int Run);

    // A filled squad: one catalogue unit per unit group, and the groups' tags where some have one.
    private sealed record Squad(string Id, IReadOnlyList<CatalogueUnit> Units)
    {
        public IReadOnlyList<string?>? Tags { get; init; }
        public int Threat => Units.Sum(u => u.Threat);
        public int UnitCount => Units.Sum(u => u.Units);

        // The slot each unit fills, for a squad filled from a pattern.
        public IReadOnlyList<Pick>? Picks { get; init; }
    }
}
