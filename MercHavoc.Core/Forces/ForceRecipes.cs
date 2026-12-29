using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;

namespace MercHavoc.Core.Forces;

/// <summary>How a squad pattern slot's tier is chosen.</summary>
public enum SlotTierKind
{
    /// <summary>Drawn from the difficulty's tier mix.</summary>
    Drawn,

    /// <summary>The lowest tier the faction has for the slot's roles.</summary>
    Low,

    /// <summary>The difficulty's tier ceiling.</summary>
    Ceiling,

    /// <summary>A named tier, capped at the ceiling.</summary>
    Exact
}

/// <summary>A squad pattern slot's tier.</summary>
/// <param name="Kind">How it is chosen.</param>
/// <param name="Value">The tier for <see cref="SlotTierKind.Exact" />; 0 otherwise.</param>
public sealed record SlotTier(SlotTierKind Kind, int Value = 0)
{
    /// <summary>A tier drawn from the mix.</summary>
    public static readonly SlotTier Drawn = new(SlotTierKind.Drawn);
}

/// <summary>A place in a squad pattern, filled with one catalogue unit.</summary>
/// <param name="Roles">The roles a unit filling it has one of.</param>
/// <param name="Tier">How its tier is chosen.</param>
/// <param name="Optional">True when the squad goes without it if it can't be filled or paid for.</param>
/// <param name="MinDifficulty">The lowest contract difficulty the squad has it at.</param>
/// <param name="Tag">The name destroy objectives count the largest unit of its group by (<see cref="ForceSpawn.GroupTags" />), or null.</param>
/// <param name="Same">True when it is filled with the unit of the slot before it, whatever its roles and tier.</param>
public sealed record SquadSlot(IReadOnlyList<string> Roles, SlotTier Tier, bool Optional = false, int MinDifficulty = 1, string? Tag = null, bool Same = false);

/// <summary>A faction-neutral squad shape, filled from a faction's catalogue.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Slots">Its slots, in order.</param>
/// <param name="MinDifficulty">The lowest contract difficulty a spawn picks it at.</param>
public sealed record SquadPattern(string Id, IReadOnlyList<SquadSlot> Slots, int MinDifficulty = 1);

/// <summary>A spawn of a force recipe: a squad from a pattern or a faction's tagged squad, copied as its budget share buys.</summary>
/// <param name="Patterns">The patterns one is picked from, of those open at the difficulty (<see cref="SquadPattern.MinDifficulty" />); empty when <paramref name="SquadTag" /> is set.</param>
/// <param name="SquadTag">The tag of the faction squad it fields, or null for a pattern.</param>
/// <param name="Share">Its share of the difficulty's budget.</param>
/// <param name="At">Where its squads enter the map.</param>
/// <param name="Order">What they do.</param>
/// <param name="Entry">How they enter the map.</param>
/// <param name="Respawn">Spawning them again once destroyed, or null for never.</param>
/// <param name="Target">True when its units are targets (<see cref="ForceSpawn.Target" />).</param>
/// <param name="MinDifficulty">The lowest contract difficulty it is part of the force at.</param>
/// <param name="Chance">The probability it is part of the force, settled when the contract is generated.</param>
/// <param name="Optional">
///     True when the spawn is left out if the faction can't fill it. A spawn that isn't optional and is part of the force
///     (<see cref="Required" />) fails the draw instead.
/// </param>
/// <param name="MaxCopies">How many copies of its squad it fields at most; null for as many as its share buys.</param>
/// <param name="Tag">The name destroy objectives count its units by (<see cref="ForceSpawn.Tag" />), or null.</param>
/// <param name="Speed">The factor on its units' speed (<see cref="ForceSpawn.Speed" />).</param>
/// <param name="OnContact">What its units do from contact on (<see cref="ForceSpawn.OnContact" />), or null.</param>
/// <param name="Column">The column its units are in (<see cref="ForceSpawn.Column" />), or null.</param>
public sealed record RecipeSpawn(
    IReadOnlyList<string> Patterns,
    string? SquadTag,
    double Share,
    ForcePlacement At,
    ForceOrder Order,
    ForceEntry Entry = ForceEntry.Ground,
    ForceRespawn? Respawn = null,
    bool Target = false,
    int MinDifficulty = 1,
    double Chance = 1,
    bool Optional = false,
    int? MaxCopies = null,
    string? Tag = null,
    double Speed = 1,
    ContactReaction? OnContact = null,
    string? Column = null)
{
    /// <summary>
    ///     True when a draw at <paramref name="difficulty" /> that can't fill it gives no force: it isn't optional and is
    ///     part of every force of that difficulty, without a chance.
    /// </summary>
    public bool Required(int difficulty) => !Optional && difficulty >= MinDifficulty && Chance >= 1;
}

/// <summary>A reinforcement of a force recipe.</summary>
/// <param name="Spawn">What spawns.</param>
/// <param name="When">What it waits for.</param>
/// <param name="Times">How many times it fires, from <see cref="IntRange.Min" /> at difficulty 1 to <see cref="IntRange.Max" /> at 10; null for without end.</param>
/// <param name="DelaySeconds">Seconds between firing and spawning.</param>
/// <param name="Notice">Text shown to the player when it spawns, or null.</param>
public sealed record RecipeReinforcement(RecipeSpawn Spawn, ForceTrigger When, IntRange? Times, double DelaySeconds, string? Notice = null);

/// <summary>What a target faction sends on top of a contract's force at some levels of its hostility to the outfit.</summary>
/// <param name="Levels">The hostilities it is sent at.</param>
/// <param name="Reinforcement">What is sent; left out when the faction can't fill it.</param>
public sealed record HostilitySpawn(IReadOnlyList<Hostility> Levels, RecipeReinforcement Reinforcement);

/// <summary>How a contract's force is generated for a kind of mission.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Label">The force kind, e.g. "Garrison with reinforcements".</param>
/// <param name="MissionTypes">The template mission types it is a default recipe of.</param>
/// <param name="Weight">Its weight among the default recipes of a mission type.</param>
/// <param name="PayMultiplier">Factor on the pay of contracts that field it.</param>
/// <param name="Ambient">True when the mission's own spawning keeps running alongside the force.</param>
/// <param name="Start">What spawns when the mission starts.</param>
/// <param name="Reinforcements">What spawns on mission events.</param>
/// <param name="StartUnits">
///     The exact number of units the start fields, in place of the guardrails' minimum; a draw with any other number is
///     drawn again. Null for the guardrails' minimum. A recipe with it isn't ambient and has no reinforcements.
/// </param>
public sealed record ForceRecipe(
    string Id,
    string Label,
    IReadOnlyList<string> MissionTypes,
    int Weight,
    double PayMultiplier,
    bool Ambient,
    IReadOnlyList<RecipeSpawn> Start,
    IReadOnlyList<RecipeReinforcement> Reinforcements,
    int? StartUnits = null)
{
    /// <summary>The factor on the difficulty's budget its start and reinforcements spend.</summary>
    public double BudgetFactor { get; init; } = 1;

    /// <summary>Where its spawns enter, each place once. One at the contract's site or points is for contracts that have them.</summary>
    public IEnumerable<ForcePlacement> Placements => Start.Concat(Reinforcements.Select(r => r.Spawn)).Select(s => s.At).Distinct();
}

/// <summary>The tier ceiling and mix of the difficulties up to <paramref name="Max" />, and the units their start fields at most.</summary>
/// <param name="Max">The highest difficulty it covers; it starts after the previous band's.</param>
/// <param name="Ceiling">The highest tier fielded.</param>
/// <param name="Mix">Weights of the tiers drawn for slots that don't name one.</param>
/// <param name="MaxStartUnits">Units the start fields at most, below the guardrails' maximum; null for that maximum.</param>
/// <param name="VariantCeiling">
///     The highest tier fielded against a faction that fields variants, but in slots that take the lowest tier the faction
///     has and slots that name a tier of a recipe the contract's template names; null for <paramref name="Ceiling" />.
/// </param>
public sealed record DifficultyBand(int Max, int Ceiling, IReadOnlyDictionary<int, int> Mix, int? MaxStartUnits = null, int? VariantCeiling = null);

/// <summary>The threat a force's start spends: <paramref name="Base" /> at difficulty 1, plus <paramref name="PerDifficulty" /> per level above.</summary>
public sealed record ForceBudget(int Base, int PerDifficulty)
{
    /// <summary>The budget at <paramref name="difficulty" />.</summary>
    public int At(int difficulty) => Base + PerDifficulty * (difficulty - 1);
}

/// <summary>Limits on generated forces.</summary>
/// <param name="MaxLiving">Enemy units alive at once on a map; kept at runtime.</param>
/// <param name="MaxStartUnits">Units the start fields at most.</param>
/// <param name="MaxFiringUnits">Units one firing of a reinforcement fields at most.</param>
/// <param name="MinStartUnits">Units the start of a force that isn't ambient fields at least; a force with fewer isn't generated.</param>
/// <param name="MaxStartSquads">Squad copies the start fields at most.</param>
/// <param name="MaxPodCopies">Squad copies a drop pod spawn fields at most.</param>
public sealed record ForceGuardrails(int MaxLiving, int MaxStartUnits, int MaxFiringUnits, int MinStartUnits, int MaxStartSquads, int MaxPodCopies);

/// <summary>The force recipe content (<see cref="ForceRecipeFile" />): budget, difficulty bands, guardrails, squad patterns, hostility spawns and recipes.</summary>
public sealed class ForceRecipes(
    ForceBudget budget,
    IReadOnlyList<DifficultyBand> difficulty,
    ForceGuardrails guardrails,
    IReadOnlyList<SquadPattern> patterns,
    IReadOnlyList<HostilitySpawn> hostility,
    IReadOnlyList<ForceRecipe> recipes)
{
    /// <summary>The start's threat budget.</summary>
    public ForceBudget Budget { get; } = budget;

    /// <summary>The difficulty bands, in ascending order, the last covering difficulty 10.</summary>
    public IReadOnlyList<DifficultyBand> Difficulty { get; } = difficulty;

    /// <summary>The limits.</summary>
    public ForceGuardrails Guardrails { get; } = guardrails;

    /// <summary>All squad patterns.</summary>
    public IReadOnlyList<SquadPattern> Patterns { get; } = patterns;

    /// <summary>What hostile target factions send on top of a contract's force.</summary>
    public IReadOnlyList<HostilitySpawn> Hostility { get; } = hostility;

    /// <summary>All recipes.</summary>
    public IReadOnlyList<ForceRecipe> Recipes { get; } = recipes;

    /// <summary>The band of <paramref name="difficulty" />.</summary>
    public DifficultyBand Band(int difficulty) => Difficulty.FirstOrDefault(b => difficulty <= b.Max) ?? Difficulty[Difficulty.Count - 1];

    /// <summary>The pattern with <paramref name="id" />, or null.</summary>
    public SquadPattern? Pattern(string id) => Patterns.FirstOrDefault(p => p.Id == id);

    /// <summary>The recipe with <paramref name="id" />, or null.</summary>
    public ForceRecipe? Recipe(string id) => Recipes.FirstOrDefault(r => r.Id == id);

    /// <summary>
    ///     At least how many units of <paramref name="spawn" /> that a destroy objective of <paramref name="tag" /> counts
    ///     every force of <paramref name="difficulty" /> fields: those of one copy of its pattern with the fewest.
    /// </summary>
    public int Counted(RecipeSpawn spawn, string? tag, int difficulty)
    {
        if (!spawn.Required(difficulty))
            return 0;
        var all = ForceSpawn.Counts(tag, spawn.Target, spawn.Tag);
        if (spawn.SquadTag != null)
            return all ? 1 : 0;
        return spawn.Patterns.Select(Pattern).OfType<SquadPattern>().Where(p => p.MinDifficulty <= difficulty)
            .Select(p => p.Slots.Count(s => !s.Optional && s.MinDifficulty <= difficulty && (all || tag != null && s.Tag == tag)))
            .DefaultIfEmpty(0).Min();
    }

    /// <summary>True when an objective of <paramref name="tag" /> can count units of <paramref name="spawn" />.</summary>
    public bool CanCount(RecipeSpawn spawn, string? tag) =>
        ForceSpawn.Counts(tag, spawn.Target, spawn.Tag) ||
        tag != null && spawn.Patterns.Select(Pattern).OfType<SquadPattern>().Any(p => p.Slots.Any(s => s.Tag == tag));

    /// <summary>
    ///     The recipes a contract of <paramref name="template" /> picks from: its own recipe, none for
    ///     <see cref="ContractTemplate.NoRecipe" />, else the default recipes of its mission type.
    /// </summary>
    public IReadOnlyList<ForceRecipe> For(ContractTemplate template) =>
        template.Recipe switch
        {
            ContractTemplate.NoRecipe => [],
            { } id => Recipe(id) is { } recipe ? [recipe] : [],
            null => Recipes.Where(r => r.MissionTypes.Contains(template.Type)).ToList()
        };
}
