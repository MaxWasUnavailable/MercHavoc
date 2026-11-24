using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Variants;
using static System.FormattableString;

namespace MercHavoc.Tests.Forces;

/// <summary>
///     A text report of the forces factions field, generated over many seeds per force recipe and difficulty: summary tables
///     per recipe, then per faction its catalogue and, per recipe and difficulty, the start's units, weapons, threat against
///     the budget, distinct entries and tier mix, the chassis and entries fielded, which units fill each pattern slot, what
///     each reinforcement brings, the seeds that generate no force, and the entries never fielded. A further table has the
///     hostility spawns of the factions that keep standing. Shares are of the units
///     the start fields; the same input gives the same report.
/// </summary>
internal sealed class FactionReport
{
    private const int ListedFailures = 30;
    private const int SummaryChassis = 4;
    private const int SummaryFills = 2;
    private static readonly string[] SummaryRoles = ["scout", "fire-support", "assault"];

    private readonly Dictionary<string, string> _chassis = new(StringComparer.OrdinalIgnoreCase);
    private readonly IReadOnlyList<int> _difficulties;
    private readonly ForceGenerator _generator;
    private readonly ForceRecipes _recipes;
    private readonly int _seeds;
    private readonly VariantBook _variants;

    /// <param name="recipes">The force recipes generated from; recipes that field nothing of their own (ambient without reinforcements) are left out.</param>
    /// <param name="variantFiles">The variant files, whose names (without extension) label the chassis of their variants.</param>
    /// <param name="seeds">The seeds generated per faction, recipe and difficulty.</param>
    public FactionReport(ForceRecipes recipes, IReadOnlyList<(string Source, string Json)> variantFiles, int seeds)
    {
        _recipes = recipes;
        _generator = new ForceGenerator(recipes);
        _seeds = seeds;
        _variants = VariantBook.Parse(variantFiles);
        foreach (var (source, json) in variantFiles)
        foreach (var variant in VariantFile.Parse(json, source).Variants)
            _chassis[variant.Id] = Path.GetFileNameWithoutExtension(source);
        _difficulties = Enumerable.Range(1, recipes.Difficulty.Max(band => band.Max)).ToList();
    }

    /// <summary>The report for the <paramref name="factions" /> with units, headed by <paramref name="header" /> and the <paramref name="problems" /> found reading them.</summary>
    public string Write(IReadOnlyList<Faction> factions, IEnumerable<string> header, IEnumerable<string> problems)
    {
        var fielding = factions.Where(f => f.Units.Count > 0).ToList();
        var recipes = _recipes.Recipes.Where(r => !r.Ambient || r.Reinforcements.Count > 0).ToList();
        var cells = fielding.SelectMany(f => recipes.SelectMany(r => _difficulties.Select(d => new Cell(this, f, r, d)))).ToList();

        var text = new StringBuilder();
        text.AppendLine("# Faction report").AppendLine();
        foreach (var line in header)
            text.AppendLine(line);
        text.AppendLine(Invariant($"{_seeds} seeds per faction, recipe and difficulty {_difficulties[0]}-{_difficulties[^1]}; budget {_recipes.Budget.Base} at difficulty 1, +{_recipes.Budget.PerDifficulty} per level."));
        var problemList = problems.ToList();
        text.AppendLine().AppendLine("Problems:" + (problemList.Count == 0 ? " none" : ""));
        foreach (var problem in problemList)
            text.AppendLine("- " + problem);

        foreach (var recipe in recipes)
            Summary(text, recipe, cells.Where(c => c.Recipe == recipe).ToList());
        Hostility(text, fielding.Where(f => f.Opposition != null).ToList());
        foreach (var faction in fielding)
            Details(text, faction, cells.Where(c => c.Faction == faction).ToList());
        return text.ToString();
    }

    private void Summary(StringBuilder text, ForceRecipe recipe, IReadOnlyList<Cell> cells)
    {
        text.AppendLine().AppendLine($"## {recipe.Id}: {recipe.Label}").AppendLine();
        text.AppendLine("| Faction | d | Forces | Units | Weapons | Threat/budget | Distinct | Tiers 1/2/3/4 % | Top chassis | " +
                        string.Join(" | ", SummaryRoles.Select(Capitalised)) + " | Reinforcements |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|" + string.Concat(SummaryRoles.Select(_ => "---|")) + "---|");
        foreach (var cell in cells)
        {
            if (cell.Forces.Count == 0)
            {
                text.AppendLine(Invariant($"| {cell.Faction.Id} | {cell.Difficulty} | 0/{_seeds} |") + string.Concat(Enumerable.Repeat(" |", 7 + SummaryRoles.Length)));
                continue;
            }

            var roles = SummaryRoles.Select(role => Shares(cell.RoleFill(role).Select(Chassis), SummaryFills));
            var reinforcements = cell.Reinforcements().Select(r => $"{r.Label} {r.Fired}{(r.Units.Count == 0 ? "" : $" ({Shares(r.Units.Select(u => u.Id), 1)})")}");
            text.AppendLine(Invariant($"| {cell.Faction.Id} | {cell.Difficulty} | {cell.Forces.Count}/{_seeds} | {cell.Units:0.0} | {cell.WeaponsText} | ") +
                            Invariant($"{cell.Threat:0}/{cell.Budget} | {cell.Distinct:0.0} | {cell.Tiers} | {Shares(cell.StartUnits.Select(Chassis), SummaryChassis)} | ") +
                            string.Join(" | ", roles) + " | " + string.Join("; ", reinforcements) + " |");
        }
    }

    // The hostility spawns by faction, difficulty and pattern: the share of seeds that fill them, and what they field.
    private void Hostility(StringBuilder text, IReadOnlyList<Faction> factions)
    {
        text.AppendLine().AppendLine("## Hostility spawns").AppendLine();
        text.AppendLine("| Faction | d | Spawn | Filled | Units | Threat (min-max) | Of budget | Squads by tier | Top chassis |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var faction in factions)
        foreach (var difficulty in _difficulties)
        {
            var byGroup = faction.Units.GroupBy(u => u.Group).ToDictionary(g => g.Key, g => g.First());
            var spawns = Enumerable.Range(0, _seeds)
                .SelectMany(seed => _generator.HostilitySpawns(Core.Reputations.Hostility.KillSquad, faction, difficulty, new SeededRandom(seed)))
                .GroupBy(r => r.When);
            foreach (var group in spawns.OrderBy(g => g.Key.Value))
            {
                var fielded = group.Select(r => r.Spawn.Groups.SelectMany(name => Enumerable.Repeat(byGroup[name], r.Spawn.Count)).ToList()).ToList();
                var threats = fielded.Select(units => units.Sum(u => u.Threat)).ToList();
                text.AppendLine(Invariant($"| {faction.Id} | {difficulty} | {string.Join("/", group.Select(r => r.Spawn.Squad).Distinct().OrderBy(id => id))} | {fielded.Count}/{_seeds} | ") +
                                Invariant($"{fielded.Average(units => units.Sum(u => u.Units)):0.0} (max {fielded.Max(units => units.Sum(u => u.Units))}) | ") +
                                Invariant($"{threats.Average():0} ({threats.Min()}-{threats.Max()}) | {100 * threats.Average() / _recipes.Budget.At(difficulty):0}% | ") +
                                Shares(fielded.Select(units => string.Join("+", units.Select(u => u.Tier).OrderByDescending(t => t)))) + " | " +
                                Shares(fielded.SelectMany(units => units).Select(Chassis), SummaryChassis) + " |");
            }
        }
    }

    private void Details(StringBuilder text, Faction faction, IReadOnlyList<Cell> cells)
    {
        text.AppendLine().AppendLine($"## Faction {faction.Id}").AppendLine();
        text.AppendLine("Catalogue: " + string.Join(", ", faction.Units.Select(u =>
            Invariant($"{u.Id} t{u.Tier} {string.Join("/", u.Roles)} th{u.Threat}") + (u.MinDifficulty > 1 ? Invariant($" d{u.MinDifficulty}") : "") +
            (u.MaxPerForce is { } max ? Invariant($" max{max}") : ""))));
        foreach (var cell in cells)
        {
            text.AppendLine().Append(Invariant($"### {cell.Recipe.Id} d{cell.Difficulty}: {cell.Forces.Count}/{_seeds} forces"));
            if (cell.Failed.Count > 0)
                text.Append($", none from seeds {string.Join(",", cell.Failed.Take(ListedFailures))}{(cell.Failed.Count > ListedFailures ? ",..." : "")}");
            if (cell.Forces.Count == 0)
            {
                text.AppendLine();
                continue;
            }

            text.AppendLine(Invariant($"; units {cell.Units:0.0} (max {cell.MaxUnits}), weapons {cell.WeaponsText}, threat {cell.Threat:0} of {cell.Budget}, ") +
                            Invariant($"distinct {cell.Distinct:0.0}, tiers 1/2/3/4 {cell.Tiers} %"));
            if (cell.StartUnits.Count > 0)
            {
                text.AppendLine("- chassis: " + Shares(cell.StartUnits.Select(Chassis)));
                foreach (var (slot, units) in cell.SlotFill().OrderByDescending(s => s.Units.Count))
                    text.AppendLine($"- slot {slot}{cell.Filled(slot, units.Count)}: " + Shares(units.Select(Chassis)));
                text.AppendLine("- entries: " + Shares(cell.StartUnits.Select(u => u.Id)));
            }

            foreach (var reinforcement in cell.Reinforcements())
                text.AppendLine($"- reinforcement {reinforcement.Label} fired in {reinforcement.Fired}" + (reinforcement.Units.Count == 0 ? "" : ": " +
                    string.Join(", ", reinforcement.Units.GroupBy(u => u).OrderByDescending(g => g.Count()).Select(g => Invariant($"{g.Key.Id} (t{g.Key.Tier}) {g.Count()}")))));
        }

        var fielded = cells.SelectMany(c => c.Fielded).ToHashSet();
        text.AppendLine().AppendLine(Invariant($"Never fielded at difficulty {_difficulties[0]}-{_difficulties[^1]}: ") +
                                     string.Join(", ", faction.Units.Where(u => !fielded.Contains(u)).Select(u => u.Id).DefaultIfEmpty("none")));
    }

    private string Chassis(CatalogueUnit unit) => unit.Variant is { } variant && _chassis.TryGetValue(variant, out var chassis) ? chassis : unit.Id;

    private int Weapons(CatalogueUnit unit) => unit.Variant is { } variant ? _variants.Find(variant)?.Loadout.Weapons.Count ?? 0 : 0;

    // Each value's share of the list, most common first, the first `top` of them.
    private static string Shares(IEnumerable<string> values, int top = int.MaxValue)
    {
        var list = values.ToList();
        return string.Join(", ", list.GroupBy(v => v).OrderByDescending(g => g.Count()).Take(top).Select(g => Invariant($"{g.Key} {100.0 * g.Count() / list.Count:0}%")));
    }

    private static string Capitalised(string role) => char.ToUpperInvariant(role[0]) + role[1..].Replace('-', ' ');

    // A reinforcement of a recipe: the share of forces it fired in and the units its firings field, by copy.
    private sealed record Firing(string Label, string Fired, IReadOnlyList<CatalogueUnit> Units);

    // The forces of one faction, recipe and difficulty over the report's seeds.
    private sealed class Cell
    {
        private readonly Dictionary<string, CatalogueUnit> _byGroup;
        private readonly FactionReport _report;

        public Cell(FactionReport report, Faction faction, ForceRecipe recipe, int difficulty)
        {
            _report = report;
            Faction = faction;
            Recipe = recipe;
            Difficulty = difficulty;
            Budget = report._recipes.Budget.At(difficulty);
            _byGroup = faction.Units.GroupBy(u => u.Group).ToDictionary(g => g.Key, g => g.First());
            var forces = Enumerable.Range(0, report._seeds)
                .Select(seed => (Seed: seed, Force: report._generator.Generate(recipe, faction, difficulty, new SeededRandom(seed))))
                .ToList();
            Forces = forces.Where(f => f.Force != null).Select(f => f.Force!).ToList();
            Failed = forces.Where(f => f.Force == null).Select(f => f.Seed).ToList();
            StartUnits = Forces.SelectMany(StartSquads).SelectMany(s => s.Groups.Select(Unit)).ToList();
        }

        public Faction Faction { get; }
        public ForceRecipe Recipe { get; }
        public int Difficulty { get; }
        public int Budget { get; }
        public IReadOnlyList<ContractForce> Forces { get; }
        public IReadOnlyList<int> Failed { get; }

        // The catalogue entries of the start's units over all forces, one per squad copy.
        public IReadOnlyList<CatalogueUnit> StartUnits { get; }

        public double Units => Forces.Average(f => f.Origin!.StartUnits);
        public int MaxUnits => Forces.Max(f => f.Origin!.StartUnits);
        public double Threat => Forces.Average(f => f.Origin!.StartThreat);
        public double Distinct => Forces.Average(f => f.Start.SelectMany(s => s.Groups).Distinct().Count());

        public string WeaponsText => Faction.FieldsVariants ? Invariant($"{(double)StartUnits.Sum(_report.Weapons) / Forces.Count:0.0}") : "-";

        public string Tiers
        {
            get
            {
                var units = Math.Max(1, StartUnits.Sum(u => u.Units));
                return string.Join("/", Enumerable.Range(1, CatalogueUnit.MaxTier).Select(t => Invariant($"{100.0 * StartUnits.Where(u => u.Tier == t).Sum(u => u.Units) / units:0}")));
            }
        }

        // The entries fielded in the start or a reinforcement of any force.
        public IEnumerable<CatalogueUnit> Fielded => Forces.SelectMany(f => f.Start.Concat(f.Reinforcements.Select(r => r.Spawn))).SelectMany(s => s.Groups).Distinct().Select(Unit);

        // The units filling the start's pattern slots, by slot: its roles, "opt-" for an optional one and "@tier" for a
        // tier other than drawn. Groups follow the pattern's slots in order, a dropped optional slot being the last.
        public IEnumerable<(string Slot, IReadOnlyList<CatalogueUnit> Units)> SlotFill() =>
            SlotUnits().GroupBy(p => Label(p.Slot), p => p.Unit).Select(g => (g.Key, (IReadOnlyList<CatalogueUnit>)g.ToList()));

        // For an optional slot, the share of the start's squads with such a slot that fill it.
        public string Filled(string slot, int fills)
        {
            if (!slot.StartsWith("opt-", StringComparison.Ordinal))
                return "";
            var squads = Forces.SelectMany(StartSquads).Count(s => _report._recipes.Pattern(s.Squad) is { } pattern && pattern.Slots.Any(x => Label(x) == slot));
            return Invariant($" (filled in {100.0 * fills / squads:0}%)");
        }

        // The units filling the start's pattern slots that take the role.
        public IEnumerable<CatalogueUnit> RoleFill(string role) => SlotUnits().Where(p => p.Slot.Roles.Contains(role)).Select(p => p.Unit);

        public IEnumerable<Firing> Reinforcements() =>
            Recipe.Reinforcements.Select(r =>
            {
                var fired = Forces.Select(f => f.Reinforcements.FirstOrDefault(fr => Of(r, fr))).Where(fr => fr != null).Select(fr => fr!).ToList();
                var units = fired.SelectMany(fr => Enumerable.Repeat(fr.Spawn, fr.Spawn.Count)).SelectMany(s => s.Groups.Select(Unit)).ToList();
                return new Firing(r.Spawn.SquadTag ?? string.Join("/", r.Spawn.Patterns), Invariant($"{100.0 * fired.Count / Forces.Count:0}%"), units);
            });

        private IEnumerable<(SquadSlot Slot, CatalogueUnit Unit)> SlotUnits() =>
            Forces.SelectMany(StartSquads)
                .Where(s => _report._recipes.Pattern(s.Squad) != null)
                .SelectMany(s => s.Groups.Select((group, i) => (Slots(_report._recipes.Pattern(s.Squad)!)[i], Unit(group))));

        // The pattern's slots at the difficulty by the position of the squad's groups, which an unfilled slot before a different one would shift.
        private IReadOnlyList<SquadSlot> Slots(SquadPattern pattern)
        {
            var slots = pattern.Slots.Where(s => s.MinDifficulty <= Difficulty).ToList();
            return slots.SkipWhile(s => !s.Optional).Select(Label).Distinct().Count() > 1
                ? throw new InvalidOperationException($"Pattern '{pattern.Id}' has an optional slot before a different one: its groups don't tell which slots they fill.")
                : slots;
        }

        private static string Label(SquadSlot slot) =>
            (slot.Optional ? "opt-" : "") + string.Join("/", slot.Roles) +
            slot.Tier.Kind switch
            {
                SlotTierKind.Drawn => "",
                SlotTierKind.Exact => Invariant($"@{slot.Tier.Value}"),
                var kind => "@" + kind.ToString().ToLowerInvariant()
            };

        // Whether the force's reinforcement comes from the recipe's.
        private static bool Of(RecipeReinforcement recipe, ForceReinforcement force) =>
            recipe.When == force.When && recipe.Spawn.At == force.Spawn.At &&
            (recipe.Spawn.SquadTag != null || recipe.Spawn.Patterns.Contains(force.Spawn.Squad));

        private static IEnumerable<ForceSpawn> StartSquads(ContractForce force) => force.Start.SelectMany(s => Enumerable.Repeat(s, s.Count));

        private CatalogueUnit Unit(string group) => _byGroup[group];
    }
}
