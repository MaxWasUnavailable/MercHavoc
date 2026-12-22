using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Contracts;

/// <summary>The mission event or condition a reinforcement waits for.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum ForceTriggerKind
{
    /// <summary>Mission time reaches <see cref="ForceTrigger.Value" /> seconds. Fires once.</summary>
    AfterSeconds,

    /// <summary>Every <see cref="ForceTrigger.Value" /> seconds of mission time, the first time after one interval.</summary>
    EverySeconds,

    /// <summary>
    ///     An objective completes: <see cref="ForceTrigger.Objective" /> is its id (fires once), or
    ///     <see cref="ForceTrigger.Required" /> or <see cref="ForceTrigger.Any" /> (fires per completion).
    /// </summary>
    ObjectiveCompleted,

    /// <summary>An objective fails; <see cref="ForceTrigger.Objective" /> as for <see cref="ObjectiveCompleted" />.</summary>
    ObjectiveFailed,

    /// <summary>
    ///     The contract's objective group number <see cref="ForceTrigger.Value" /> starts: a stage of a staged contract, else
    ///     one of the mission's groups that keep one of the contract's objectives, numbered from 1 in the mission's order,
    ///     the order the game plays them in. Fires once.
    /// </summary>
    ObjectiveGroup,

    /// <summary>Extraction becomes available. Fires once.</summary>
    ExtractionAvailable,

    /// <summary>The player's unit comes within <see cref="ForceTrigger.Value" /> units of the extraction.</summary>
    NearExtraction,

    /// <summary>At most <see cref="ForceTrigger.Value" /> enemy units are active on the map, the force's and any others.</summary>
    EnemiesAtMost,

    /// <summary>At least <see cref="ForceTrigger.Value" /> percent of the units the force has fielded are destroyed.</summary>
    ForceDestroyedPercent,

    /// <summary>The player's unit drops below <see cref="ForceTrigger.Value" /> percent health.</summary>
    UnitHealthBelowPercent,

    /// <summary>A squadmate is lost.</summary>
    SquadmateLost,

    /// <summary>A unit of the force is in combat or destroyed for the first time. Fires once.</summary>
    Contact,

    /// <summary>
    ///     What an objective is about is taken (<see cref="ObjectiveStatus.Taken" />): the cargo of a recover objective is
    ///     picked up, any other objective completes; <see cref="ForceTrigger.Objective" /> as for <see cref="ObjectiveCompleted" />.
    /// </summary>
    ObjectiveTaken
}

/// <summary>
///     What a reinforcement waits for. A trigger fires when its event happens or its condition becomes true; a condition
///     fires again only after it was false in between, so <see cref="ForceTriggerKind.EnemiesAtMost" /> refills once per
///     drop. Kinds that can happen only once in a mission don't <see cref="Repeats" />.
/// </summary>
/// <param name="Kind">What it waits for.</param>
/// <param name="Value">Seconds, a group number, a distance, a count or a percentage, by <paramref name="Kind" />; 0 if unused.</param>
/// <param name="Objective">
///     For the objective kinds: an objective id, <see cref="Required" /> or <see cref="Any" />; null otherwise.
/// </param>
public sealed record ForceTrigger(ForceTriggerKind Kind, double Value = 0, string? Objective = null)
{
    /// <summary>The <see cref="Objective" /> that matches any required objective.</summary>
    public const string Required = "required";

    /// <summary>The <see cref="Objective" /> that matches any objective.</summary>
    public const string Any = "any";

    /// <summary>The objective id it names, or null when it names none or a group of objectives.</summary>
    [JsonIgnore]
    public string? ObjectiveId => Objective is null or Required or Any ? null : Objective;

    /// <summary>
    ///     True when it fires whatever happens in the mission, once an objective of <paramref name="stage" /> is active: by the
    ///     clock, or as that stage or an earlier one starts.
    /// </summary>
    public bool IsCertain(int stage) =>
        Kind is ForceTriggerKind.AfterSeconds or ForceTriggerKind.EverySeconds || Kind == ForceTriggerKind.ObjectiveGroup && Value <= stage;

    /// <summary>True when it can fire more than once in a mission.</summary>
    [JsonIgnore]
    public bool Repeats => Kind switch
    {
        ForceTriggerKind.AfterSeconds or ForceTriggerKind.ObjectiveGroup or ForceTriggerKind.ExtractionAvailable or ForceTriggerKind.Contact => false,
        ForceTriggerKind.ObjectiveCompleted or ForceTriggerKind.ObjectiveFailed or ForceTriggerKind.ObjectiveTaken => ObjectiveId == null,
        _ => true
    };
}
