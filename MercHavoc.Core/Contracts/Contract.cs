using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Reputations;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>How a contract's mission ended. Every ending but <see cref="Completed" /> fails the contract.</summary>
public enum ContractEnding
{
    /// <summary>The required objectives were completed.</summary>
    Completed,

    /// <summary>The time limit ran out first.</summary>
    TimeLimitExpired,

    /// <summary>The game failed the mission first, such as when an escorted unit was destroyed.</summary>
    ObjectiveFailed,

    /// <summary>The outfit's unit was destroyed first.</summary>
    UnitLost,

    /// <summary>The outfit left the mission before any other ending: the contract is abandoned.</summary>
    Withdrawn
}

/// <summary>An objective of a contract.</summary>
/// <param name="Id">The game's objective asset name, or for an objective the game mode adds, its content id.</param>
/// <param name="Label">Objective type for the player.</param>
/// <param name="Required">True for a main objective; false for a bonus objective.</param>
/// <param name="Spec">What an objective the game mode adds asks; null for one of the mission's own objectives.</param>
public sealed record ContractObjective(string Id, string Label, bool Required, ObjectiveSpec? Spec)
{
    /// <summary>The stage of the contract it is played in, from 1.</summary>
    public int Stage { get; init; } = 1;

    /// <summary>The notice shown when its stage starts, or null for the stage's default (<see cref="ContractStages.Notices" />).</summary>
    public string? Notice { get; init; }

    /// <summary>True for an escort of the mission that is brought to the contract's site (<see cref="Contract.Site" />).</summary>
    public bool ToSite { get; init; }

    /// <summary>True when the player isn't told of it before its stage starts.</summary>
    public bool Hidden { get; init; }

    /// <summary>How many of its pieces one of the mission's own objectives requires, or null for all of them.</summary>
    public ObjectiveShare? Share { get; init; }
}

/// <summary>The twist a contract has (<see cref="Contracts.Twist" />).</summary>
/// <param name="Id">The twist's content id.</param>
/// <param name="Label">Its name for the player, or null when it is met in play.</param>
public sealed record ContractTwist(string Id, string? Label);

/// <summary>The enemy force of a contract's mission.</summary>
/// <param name="EnemyType">The game's enemy type asset to field, or null for the map's own units.</param>
/// <param name="SpawnModifier">The mission's spawn modifier.</param>
/// <param name="PointLimitModifier">The mission's spawn point limit modifier.</param>
public sealed record EnemyMix(string? EnemyType, double SpawnModifier, double PointLimitModifier);

/// <summary>What a contract changes about the outfit's reputation, as posted.</summary>
/// <param name="StandingGain">Standing gained with the employer on completion.</param>
/// <param name="StandingLoss">Standing lost with the employer on failure.</param>
/// <param name="NotorietyGain">Notoriety gained on completion.</param>
/// <param name="NotorietyLoss">Notoriety lost on failure.</param>
/// <param name="OppositionLoss">Standing lost with the target faction on completion.</param>
/// <param name="FailedOppositionLoss">Standing lost with the target faction on failure.</param>
public sealed record ContractStakes(int StandingGain, int StandingLoss, int NotorietyGain, int NotorietyLoss, int OppositionLoss, int FailedOppositionLoss)
{
    /// <summary>The stakes of a contract generated without a reputation.</summary>
    public static ContractStakes None { get; } = new(0, 0, 0, 0, 0, 0);
}

/// <summary>A job offered to the outfit: a mission of the game with the contract's objectives, enemies and terms.</summary>
/// <param name="Id">Unique id on the outfit's boards.</param>
/// <param name="TemplateId">The template it was generated from.</param>
/// <param name="Name">Name for the player.</param>
/// <param name="EmployerId">The employer's content id.</param>
/// <param name="EmployerName">The employer's name.</param>
/// <param name="TargetId">The target faction's content id.</param>
/// <param name="TargetName">The target faction's name.</param>
/// <param name="Mission">The game's mission asset name.</param>
/// <param name="Region">The name of the sector its map lies in, as posted.</param>
/// <param name="Map">The map's name.</param>
/// <param name="Objectives">The objectives, by stage and within one in the mission's order.</param>
/// <param name="Difficulty">Difficulty from 1 to 10; also the mission's difficulty in the game.</param>
/// <param name="Enemies">The enemy force.</param>
/// <param name="TimeLimitSeconds">The in-mission time limit, or null for none.</param>
/// <param name="Days">Days the contract takes on the outfit's calendar.</param>
/// <param name="Pay">Scrip paid on completion, without its bonus objectives and the pieces beyond a share.</param>
/// <param name="BonusPerObjective">Scrip added per completed bonus objective.</param>
/// <param name="SalvageSharePercent">The outfit's share of the salvage.</param>
/// <param name="Stakes">What it changes about the outfit's reputation.</param>
/// <param name="Briefing">The briefing for the player (<see cref="BriefingContent" />), or null if none is written yet.</param>
/// <param name="Force">The enemy force the contract fields, or null for the map's own spawning.</param>
/// <param name="MaxSquadmates">The most squadmates that deploy beside the main unit, or null for the squad's own size.</param>
/// <param name="Type">Its template's mission type (<see cref="ContractTemplate.MissionTypes" />), or null for none.</param>
/// <param name="Turned">True when the mission's map is turned by 180 degrees; false for the map as made.</param>
public sealed record Contract(
    string Id,
    string TemplateId,
    string Name,
    string EmployerId,
    string EmployerName,
    string TargetId,
    string TargetName,
    string Mission,
    string Region,
    string Map,
    IReadOnlyList<ContractObjective> Objectives,
    int Difficulty,
    EnemyMix Enemies,
    int? TimeLimitSeconds,
    int Days,
    int Pay,
    int BonusPerObjective,
    int SalvageSharePercent,
    ContractStakes Stakes,
    string? Briefing,
    ContractForce? Force,
    int? MaxSquadmates,
    string? Type,
    bool Turned)
{
    /// <summary>The word picked for each of its template's vars (<see cref="ContractTemplate.Vars" />).</summary>
    public IReadOnlyDictionary<string, string> Vars { get; init; } = new Dictionary<string, string>();

    /// <summary>The hand-made map (<see cref="Maps.MapLayout" />) built in its mission's scene, or null for the scene's own.</summary>
    public string? Layout { get; init; }

    /// <summary>The point of its map its objectives and force can name, or null for none.</summary>
    public ContractSite? Site { get; init; }

    /// <summary>
    ///     The points of its map its objectives and force can name, in the order drawn for it: the first that can be used in the
    ///     mission is the contract's point.
    /// </summary>
    public IReadOnlyList<ContractPoint> Points { get; init; } = [];

    /// <summary>The employer's troops that fight beside the outfit, or null for none.</summary>
    public ContractAllies? Allies { get; init; }

    /// <summary>Scrip added per piece beyond the share of its <see cref="Rest" /> objective; 0 without one.</summary>
    public int PayPerPiece { get; init; }

    /// <summary>Its bonus objective for the pieces beyond a share, or null.</summary>
    [JsonIgnore]
    public ContractObjective? Rest => Objectives.FirstOrDefault(o => o.Spec?.Rest != null);

    /// <summary>Its bonus objectives that pay <see cref="BonusPerObjective" /> each: all but <see cref="Rest" />.</summary>
    [JsonIgnore]
    public IEnumerable<ContractObjective> Bonuses => Objectives.Where(o => !o.Required && o.Spec?.Rest == null);

    /// <summary>Its twist, or null for none. What the twist changes is in the contract's terms, objectives, force and pay.</summary>
    public ContractTwist? Twist { get; init; }

    /// <summary>True when its objectives are played in more than one stage, one after the other.</summary>
    [JsonIgnore]
    public bool IsStaged => Objectives.Any(o => o.Stage > 1);

    /// <summary>True when the contract fields a force and that force is finite (<see cref="ContractForce.IsFinite" />).</summary>
    [JsonIgnore]
    public bool HasFiniteForce => Force is { IsFinite: true };

    /// <summary>The units on each side of a duel, the squadmates and the main unit; 0 for any other contract.</summary>
    [JsonIgnore]
    public int DuelSize => Type == ContractTemplate.DuelType && MaxSquadmates is { } squadmates ? squadmates + 1 : 0;

    /// <summary>What the target faction sends on top of its force (<see cref="ContractForce.Hostility" />).</summary>
    [JsonIgnore]
    public Hostility Hostility => Force?.Hostility ?? Hostility.None;

    /// <summary>
    ///     Its objectives that count units its force doesn't field enough of (<see cref="ContractForce.Counted" />), all of
    ///     them when it fields no force, and its protect objectives until cleared when it fields no finite force
    ///     (<see cref="HasFiniteForce" />), whose area would never be cleared. Such a contract can't be played.
    /// </summary>
    public IEnumerable<ContractObjective> UnfieldedObjectives() =>
        Objectives.Where(o => o.Spec switch
        {
            { CountsUnits: true } spec => (Force?.Counted(spec.Tag, spec.NeedsNumber ? o.Stage : null) ?? 0) < spec.NeedsUnits,
            { Protect.UntilCleared: true } => !HasFiniteForce,
            _ => false
        });

    /// <summary>
    ///     True when each unit its destroy objectives of <paramref name="tag" /> count is marked, as one of them needs a number
    ///     of them or reveals them, else one at a time.
    /// </summary>
    public bool MarksEach(string? tag) => Objectives.Any(o => o.Spec is { Kind: ObjectiveKind.Destroy, MarksEach: true } spec && spec.Tag == tag);

    /// <summary>The endings that fail this contract.</summary>
    public IReadOnlyList<ContractEnding> FailureConditions() =>
        TimeLimitSeconds == null
            ? [ContractEnding.ObjectiveFailed, ContractEnding.UnitLost, ContractEnding.Withdrawn]
            : [ContractEnding.TimeLimitExpired, ContractEnding.ObjectiveFailed, ContractEnding.UnitLost, ContractEnding.Withdrawn];
}
