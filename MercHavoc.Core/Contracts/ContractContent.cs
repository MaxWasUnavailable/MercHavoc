using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Factions;

namespace MercHavoc.Core.Contracts;

/// <summary>An inclusive range of whole numbers.</summary>
public sealed record IntRange(int Min, int Max);

/// <summary>An objective a contract of a template can include: one of its mission's objectives, or one the game mode adds.</summary>
/// <param name="Id">The game's objective asset name, or for an objective the game mode adds, its content id.</param>
/// <param name="Label">Objective type for the player, with placeholders (<see cref="BriefingText" />).</param>
/// <param name="Required">True for a main objective the contract must complete; false for a bonus objective.</param>
/// <param name="Spec">What an objective the game mode adds asks; null for one of the mission's own objectives.</param>
public sealed record ObjectiveOption(string Id, string Label, bool Required, ObjectiveSpec? Spec = null)
{
    /// <summary>The stage it is played in, from 1 (<see cref="ContractTemplate.IsStaged" />).</summary>
    public int Stage { get; init; } = 1;

    /// <summary>The notice shown when its stage starts, with placeholders as the label, or null.</summary>
    public string? Notice { get; init; }

    /// <summary>True for an escort of the mission that is brought to the template's site (<see cref="ContractTemplate.Site" />).</summary>
    public bool ToSite { get; init; }

    /// <summary>How many of its pieces one of the mission's own objectives requires, or null for all of them.</summary>
    public ObjectiveShare? Share { get; init; }
}

/// <summary>A kind of contract on one of the game's missions.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Name">Contract name for the player.</param>
/// <param name="Mission">The game's mission asset name the contract is played on.</param>
/// <param name="Region">The name of the sector its map lies in (<see cref="Worlds.World.SectorOf" />).</param>
/// <param name="Map">The map's name.</param>
/// <param name="Native">Id of the faction whose units the map fields by itself.</param>
/// <param name="Employers">Ids of the employer factions that post it.</param>
/// <param name="Targets">Ids of the factions it can be fought against.</param>
/// <param name="Objectives">
///     The objectives a contract picks from, in the mission's order; every contract includes those the game mode adds, and
///     all of them when the template is staged.
/// </param>
/// <param name="Difficulty">The range of contract difficulty, 1 to 10.</param>
/// <param name="Days">Days the contract takes on the outfit's calendar.</param>
/// <param name="TimeLimitMinutes">The range of the in-mission time limit, or null for no limit.</param>
/// <param name="BasePay">Pay in Scrip before difficulty and employer.</param>
public sealed record ContractTemplate(
    string Id,
    string Name,
    string Mission,
    string Region,
    string Map,
    string Native,
    IReadOnlyList<string> Employers,
    IReadOnlyList<string> Targets,
    IReadOnlyList<ObjectiveOption> Objectives,
    IntRange Difficulty,
    int Days,
    IntRange? TimeLimitMinutes,
    int BasePay)
{
    /// <summary>
    ///     The mission types a template can have: what the contract asks, shown on the board, matched by briefings,
    ///     selecting a default force recipe and weighing the standing a failure costs.
    /// </summary>
    public static readonly IReadOnlyList<string> MissionTypes =
        ["strike", "installations", "assassination", ConvoyType, "recovery", "defence", "escort", DuelType, FrontlineType];

    /// <summary>The mission type of stopping a column (<see cref="MissionTypes" />).</summary>
    public const string ConvoyType = "convoy";

    /// <summary>The mission type of a fight against a squad matched to the player's own (<see cref="MissionTypes" />).</summary>
    public const string DuelType = "duel";

    /// <summary>
    ///     The mission type of fighting beside the employer's own troops (<see cref="Allies" />) in a contested sector, for one
    ///     of its two sides against the other (<see cref="MissionTypes" />).
    /// </summary>
    public const string FrontlineType = "frontline";

    /// <summary>The <see cref="Recipe" /> that keeps the map's own spawning.</summary>
    public const string NoRecipe = "none";

    /// <summary>
    ///     Ids of the hand-written forces (<see cref="ForceContent" />) its contracts can field; a contract fields one of its
    ///     target's faction where there is one, ahead of any recipe.
    /// </summary>
    public IReadOnlyList<string> Forces { get; init; } = [];

    /// <summary>The most squadmates its contracts field beside the main unit, or null for the squad's own size.</summary>
    public int? MaxSquadmates { get; init; }

    /// <summary>Its mission type (<see cref="MissionTypes" />).</summary>
    public string Type { get; init; } = "";

    /// <summary>
    ///     The force recipe its contracts generate their force from, ahead of the type's; <see cref="NoRecipe" /> keeps the
    ///     map's own spawning; null for the type's.
    /// </summary>
    public string? Recipe { get; init; }

    /// <summary>Why its contracts keep the map as made (<see cref="Contract.Turned" />); null when they can turn it.</summary>
    public string? AsMade { get; init; }

    /// <summary>The hand-made map (<see cref="Maps.MapLayout" />) built in its mission's scene, or null for the scene's own.</summary>
    public string? Layout { get; init; }

    /// <summary>The point of its map its objectives and forces can name, or null for none.</summary>
    public ContractSite? Site { get; init; }

    /// <summary>The points of its map its objectives and forces can name, one of which is drawn per contract.</summary>
    public IReadOnlyList<ContractPoint> Points { get; init; } = [];

    /// <summary>The employer's troops its contracts field beside the outfit; null for any type but <see cref="FrontlineType" />.</summary>
    public AllyTerms? Allies { get; init; }

    /// <summary>What <paramref name="placement" /> names that the template doesn't have, such as <c>the site</c>; null when it has it.</summary>
    public string? Lacks(ForcePlacement? placement) => placement switch
    {
        { Kind: ForcePlacementKind.Site } when Site == null => "the site",
        { Kind: ForcePlacementKind.Points } when Points.Count == 0 => "the points",
        { Kind: ForcePlacementKind.Point } when ContractPoint.At(Points, placement) == null => $"the point '{placement.Target}'",
        { Kind: ForcePlacementKind.AroundSites } when Objectives.All(o => o.Spec?.Protect == null) => "sites to protect",
        _ => null
    };

    /// <summary>
    ///     The placeholders of its own (<see cref="Briefing" /> and objective labels) and the words each can stand for, one of
    ///     which is picked per contract.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Vars { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Where the content files have it, as file and line, for problems.</summary>
    public string Source { get; init; } = "";

    /// <summary>The lines its contracts' briefings are picked from; empty for the general ones (<see cref="BriefingContent" />).</summary>
    public IReadOnlyList<BriefingLine> Briefing { get; init; } = [];

    /// <summary>The most stages a template has.</summary>
    public const int MaxStages = 4;

    /// <summary>
    ///     True when its objectives are in more than one stage: a stage starts once the required objectives of the one before
    ///     are done.
    /// </summary>
    public bool IsStaged => Objectives.Any(o => o.Stage > 1);

    /// <summary>
    ///     True when the objective <paramref name="id" /> is one the game mode adds without a place of its own (survive,
    ///     destroy, spare, allies), so a <see cref="ForcePlacementKind.NearObjective" /> placement can't name it.
    /// </summary>
    public bool HasNoPlace(string id) => Objectives.Any(o => o.Id == id && o.Spec is { Kind: ObjectiveKind.Survive or ObjectiveKind.Destroy or ObjectiveKind.Spare or ObjectiveKind.Escort or ObjectiveKind.Rest or ObjectiveKind.Allies });

    /// <summary>
    ///     The kind of the objective <paramref name="id" /> as content writes it, such as <c>survive</c>; empty for one of
    ///     the mission's own.
    /// </summary>
    public string KindName(string id) => Objectives.FirstOrDefault(o => o.Id == id)?.Spec?.Kind.ToString().ToLowerInvariant() ?? "";

    /// <summary>The player's name of the mission type <paramref name="type" />, such as <c>Convoy</c>.</summary>
    public static string TypeName(string type) => type == "" ? "" : char.ToUpperInvariant(type[0]) + type.Substring(1);
}

/// <summary>A problem of a template, which leaves it out.</summary>
public sealed record TemplateProblem(ContractTemplate Template, string Problem)
{
    /// <summary>The problem with its template, file and line.</summary>
    public string Located => $"{Template.Source}: {this}";

    /// <summary>The problem with its template.</summary>
    public override string ToString() => $"template '{Template.Id}': {Problem}";
}

/// <summary>How pay scales.</summary>
/// <param name="PerDifficulty">Scrip added per difficulty level.</param>
/// <param name="BonusPerObjective">Scrip per completed bonus objective, before the employer's multiplier.</param>
/// <param name="RoundTo">Pay is rounded to a multiple of this.</param>
/// <param name="SalvageSharePercent">The range of the outfit's salvage share.</param>
public sealed record PayScale(int PerDifficulty, int BonusPerObjective, int RoundTo, IntRange SalvageSharePercent)
{
    /// <summary>The part of its pay a contract with an <see cref="ObjectiveShare" /> earns at the share.</summary>
    public double ShareFactor { get; init; } = 1;

    /// <summary>The part of its pay the pieces beyond the share earn on top, spread evenly over them.</summary>
    public double RestFactor { get; init; }

    /// <summary>The factor on the pay and bonuses of a contract in a contested sector.</summary>
    public double ContestedFactor { get; init; } = 1;

    /// <summary>The factor on the pay and bonuses of a frontline contract, in place of <see cref="ContestedFactor" />.</summary>
    public double FrontlineFactor { get; init; } = 1;
}

/// <summary>How the enemy force scales with difficulty above 1, on top of the game's own scaling by mission difficulty.</summary>
public sealed record EnemyScaling(double SpawnModifierPerDifficulty, double PointLimitModifierPerDifficulty);

/// <summary>The contract content: the board's rules, pay and enemy scaling, factions (employers and targets alike) and templates.</summary>
public sealed class ContractContent(
    BoardRules board,
    PayScale pay,
    EnemyScaling enemies,
    IReadOnlyList<Faction> factions,
    IReadOnlyList<ContractTemplate> templates,
    bool isPartial = false)
{
    /// <summary>What a contract board holds.</summary>
    public BoardRules Board { get; } = board;

    /// <summary>How pay scales.</summary>
    public PayScale Pay { get; } = pay;

    /// <summary>How the enemy force scales.</summary>
    public EnemyScaling Enemies { get; } = enemies;

    /// <summary>All factions.</summary>
    public IReadOnlyList<Faction> Factions { get; } = factions;

    /// <summary>The factions that hire the outfit.</summary>
    public IReadOnlyList<Faction> Employers { get; } = factions.Where(f => f.IsEmployer).ToList();

    /// <summary>All templates.</summary>
    public IReadOnlyList<ContractTemplate> Templates { get; } = templates;

    /// <summary>
    ///     True when templates are left out for their problems, so that other content can refer to what none of
    ///     <see cref="Templates" /> has.
    /// </summary>
    public bool IsPartial { get; } = isPartial;

    /// <summary>This content without the templates of <paramref name="problems" />.</summary>
    public ContractContent Without(IReadOnlyCollection<TemplateProblem> problems)
    {
        var broken = problems.Select(p => p.Template.Id).ToHashSet();
        return broken.Count == 0 ? this : new ContractContent(Board, Pay, Enemies, Factions, Templates.Where(t => !broken.Contains(t.Id)).ToList(), true);
    }

    /// <summary>
    ///     This content with every faction fielding only what is installed (<see cref="Faction.Available" />), so templates
    ///     aren't offered against a target whose catalogue can no longer field their recipes. <paramref name="notes" />
    ///     has one info line per entry left out.
    /// </summary>
    public ContractContent Available(ContentCatalog content, out IReadOnlyList<string> notes) =>
        WithFactions(faction => (faction.Available(content, out var factionNotes), factionNotes), out notes);

    /// <summary>
    ///     This content with every faction fielding the variants that can be spawned now, with their threats from their
    ///     market prices, and the modded units it draws (<see cref="Faction.Fielding" />), so templates aren't offered against
    ///     a target that can no longer field their recipes. <paramref name="notes" /> has one info line per entry left out.
    /// </summary>
    public ContractContent Fielding(Func<string, bool> spawnable, Func<string, int?> price, IReadOnlyList<CatalogueUnit> modded,
        out IReadOnlyList<string> notes) =>
        WithFactions(faction => (faction.Fielding(spawnable, price, modded, out var factionNotes), factionNotes), out notes);

    /// <summary>
    ///     This content with every faction fielding only the imported units that are <paramref name="available" />
    ///     (<see cref="Faction.Importing" />). <paramref name="notes" /> has one info line per entry left out.
    /// </summary>
    public ContractContent Importing(Func<string, bool> available, out IReadOnlyList<string> notes) =>
        WithFactions(faction => (faction.Importing(available, out var factionNotes), factionNotes), out notes);

    private ContractContent WithFactions(Func<Faction, (Faction Faction, IReadOnlyList<string> Notes)> change, out IReadOnlyList<string> notes)
    {
        var changed = Factions.Select(change).ToList();
        notes = changed.SelectMany(c => c.Notes).ToList();
        return changed.Zip(Factions, (c, faction) => ReferenceEquals(c.Faction, faction)).All(same => same)
            ? this
            : new ContractContent(Board, Pay, Enemies, changed.Select(c => c.Faction).ToList(), Templates, IsPartial);
    }

    /// <summary>The faction with <paramref name="id" /> if it hires the outfit, or null.</summary>
    public Faction? Employer(string id) => Employers.FirstOrDefault(e => e.Id == id);

    /// <summary>The faction with <paramref name="id" />, or null.</summary>
    public Faction? Faction(string id) => Factions.FirstOrDefault(f => f.Id == id);

    /// <summary>The template with <paramref name="id" />, or null.</summary>
    public ContractTemplate? Template(string id) => Templates.FirstOrDefault(t => t.Id == id);
}
