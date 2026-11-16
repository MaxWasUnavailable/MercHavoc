using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>An inclusive range of whole numbers.</summary>
public sealed record IntRange(int Min, int Max);

/// <summary>A party that hires the outfit.</summary>
/// <param name="Id">Content id; standing is kept per employer id.</param>
/// <param name="Name">Name for the player.</param>
/// <param name="PayMultiplier">Factor on the pay and bonuses of its contracts.</param>
/// <param name="StandingGain">Standing gained with the employer for a completed contract.</param>
/// <param name="StandingLoss">Standing lost with the employer for a failed contract.</param>
/// <param name="Targets">Ids of the factions it hires the outfit against.</param>
/// <param name="Kind">What sort of employer it is, for briefings; empty if not set.</param>
public sealed record Employer(string Id, string Name, double PayMultiplier, int StandingGain, int StandingLoss, IReadOnlyList<string> Targets, string Kind = "");

/// <summary>A faction contracts are fought against.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Name">Name for the player.</param>
/// <param name="EnemyType">
///     The game's enemy type asset that fields this faction's units on a map whose own units belong to another faction;
///     null if it can only be fought on its own maps.
/// </param>
/// <param name="Kind">What sort of faction it is, for briefings; empty if not set.</param>
public sealed record TargetFaction(string Id, string Name, string? EnemyType, string Kind = "");

/// <summary>An objective a contract of a template can include: one of its mission's objectives, or one the game mode adds.</summary>
/// <param name="Id">The game's objective asset name, or for an objective the game mode adds, its content id.</param>
/// <param name="Label">Objective type for the player.</param>
/// <param name="Required">True for a main objective the contract must complete; false for a bonus objective.</param>
/// <param name="Spec">What an objective the game mode adds asks; null for one of the mission's own objectives.</param>
public sealed record ObjectiveOption(string Id, string Label, bool Required, ObjectiveSpec? Spec = null);

/// <summary>A kind of contract on one of the game's missions.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Name">Contract name for the player.</param>
/// <param name="Mission">The game's mission asset name the contract is played on.</param>
/// <param name="Region">The strategic-map region.</param>
/// <param name="Map">The map's name.</param>
/// <param name="Native">Id of the faction whose units the map fields by itself.</param>
/// <param name="Employers">Ids of the employers that post it.</param>
/// <param name="Targets">Ids of the factions it can be fought against.</param>
/// <param name="Objectives">
///     The objectives a contract picks from, in the mission's order; every contract includes those the game mode adds.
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
    /// <summary>Ids of the forces (<see cref="ForceContent" />) its contracts can field; empty for the map's own spawning.</summary>
    public IReadOnlyList<string> Forces { get; init; } = [];

    /// <summary>The most squadmates its contracts field beside the main unit, or null for the squad's own size.</summary>
    public int? MaxSquadmates { get; init; }

    /// <summary>
    ///     True when the objective <paramref name="id" /> is one the game mode adds without a place of its own (survive,
    ///     destroy), so a <see cref="ForcePlacementKind.NearObjective" /> placement can't name it.
    /// </summary>
    public bool HasNoPlace(string id) => Objectives.Any(o => o.Id == id && o.Spec is { Kind: ObjectiveKind.Survive or ObjectiveKind.Destroy });

    /// <summary>
    ///     The kind of the objective <paramref name="id" /> as content writes it, such as <c>survive</c>; empty for one of
    ///     the mission's own.
    /// </summary>
    public string KindName(string id) => Objectives.FirstOrDefault(o => o.Id == id)?.Spec?.Kind.ToString().ToLowerInvariant() ?? "";
}

/// <summary>How pay scales.</summary>
/// <param name="PerDifficulty">Scrip added per difficulty level.</param>
/// <param name="BonusPerObjective">Scrip per completed bonus objective, before the employer's multiplier.</param>
/// <param name="RoundTo">Pay is rounded to a multiple of this.</param>
/// <param name="SalvageSharePercent">The range of the outfit's salvage share.</param>
public sealed record PayScale(int PerDifficulty, int BonusPerObjective, int RoundTo, IntRange SalvageSharePercent);

/// <summary>How the enemy force scales with difficulty above 1, on top of the game's own scaling by mission difficulty.</summary>
public sealed record EnemyScaling(double SpawnModifierPerDifficulty, double PointLimitModifierPerDifficulty);

/// <summary>The contract content: board size, pay and enemy scaling, employers, factions and templates.</summary>
public sealed class ContractContent(
    int boardSize,
    PayScale pay,
    EnemyScaling enemies,
    IReadOnlyList<Employer> employers,
    IReadOnlyList<TargetFaction> factions,
    IReadOnlyList<ContractTemplate> templates)
{
    /// <summary>The number of contracts posted at a time.</summary>
    public int BoardSize { get; } = boardSize;

    /// <summary>How pay scales.</summary>
    public PayScale Pay { get; } = pay;

    /// <summary>How the enemy force scales.</summary>
    public EnemyScaling Enemies { get; } = enemies;

    /// <summary>All employers.</summary>
    public IReadOnlyList<Employer> Employers { get; } = employers;

    /// <summary>All target factions.</summary>
    public IReadOnlyList<TargetFaction> Factions { get; } = factions;

    /// <summary>All templates.</summary>
    public IReadOnlyList<ContractTemplate> Templates { get; } = templates;

    /// <summary>The employer with <paramref name="id" />, or null.</summary>
    public Employer? Employer(string id) => Employers.FirstOrDefault(e => e.Id == id);

    /// <summary>The faction with <paramref name="id" />, or null.</summary>
    public TargetFaction? Faction(string id) => Factions.FirstOrDefault(f => f.Id == id);

    /// <summary>The template with <paramref name="id" />, or null.</summary>
    public ContractTemplate? Template(string id) => Templates.FirstOrDefault(t => t.Id == id);
}
