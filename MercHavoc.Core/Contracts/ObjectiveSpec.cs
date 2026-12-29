using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Contracts;

/// <summary>What an objective the game mode adds to a mission asks of the player.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum ObjectiveKind
{
    /// <summary>Hold out for <see cref="ObjectiveSpec.Seconds" /> from when the objective activates.</summary>
    Survive,

    /// <summary>Bring the player's unit within <see cref="ObjectiveSpec.Radius" /> of <see cref="ObjectiveSpec.Place" />.</summary>
    Reach,

    /// <summary>
    ///     Destroy the units of the contract's force whose spawns carry <see cref="ObjectiveSpec.Tag" />, or its targets
    ///     without one (<see cref="ForceTargets" />).
    /// </summary>
    Destroy,

    /// <summary>
    ///     Pick up the cargo at <see cref="ObjectiveSpec.Place" /> with the player's unit and bring it within
    ///     <see cref="ObjectiveSpec.Radius" /> of <see cref="ObjectiveSpec.DeliverTo" />.
    /// </summary>
    Recover,

    /// <summary>Keep sites from being destroyed (<see cref="ObjectiveSpec.Protect" />).</summary>
    Protect,

    /// <summary>
    ///     Interact with each of <see cref="ObjectiveSpec.Sites" /> spots at <see cref="ObjectiveSpec.Place" /> with the player's
    ///     unit and stay at it for <see cref="ObjectiveSpec.Seconds" />.
    /// </summary>
    Work,

    /// <summary>
    ///     Leave the units of the contract's force tagged <see cref="ObjectiveSpec.Tag" /> alone: it fails once
    ///     <see cref="ObjectiveSpec.Losses" /> of them are destroyed.
    /// </summary>
    Spare,

    /// <summary>Bring units of the player's side home (<see cref="ObjectiveSpec.Escort" />).</summary>
    Escort,

    /// <summary>The pieces of one of the mission's own objectives beyond its share, as a bonus (<see cref="ObjectiveSpec.Rest" />).</summary>
    Rest,

    /// <summary>Bring the contract's allies through: it fails once <see cref="ObjectiveSpec.Losses" /> of them are destroyed.</summary>
    Allies
}

/// <summary>An objective the game mode adds to a contract's mission, with its parameters (<see cref="ObjectiveCheck" />).</summary>
/// <param name="Kind">What it asks.</param>
/// <param name="Seconds">Survive: how long to hold out. Reach: how long to stay, 0 for not at all. Work: how long each spot takes.</param>
/// <param name="Place">
///     Where the place is, in the force placement grammar: a defend point of the spawn sectors (<c>sectors</c>) or of
///     one sector (<c>sector:&lt;name&gt;</c>), a wave area, an objective's position, the contract's site or the extraction
///     (<see cref="ForcePlacement.TakesObjectives" />).
/// </param>
/// <param name="Radius">Reach: how close the player's unit has to come. Recover: how close to the delivery point.</param>
/// <param name="Tag">
///     Destroy and spare: the tag of the units it counts (<see cref="ForceSpawn.Tag" />, <see cref="ForceSpawn.GroupTags" />);
///     null for the force's targets (<see cref="ForceSpawn.Target" />).
/// </param>
/// <param name="DeliverTo">Recover: where the cargo is delivered, in the same grammar as <paramref name="Place" />.</param>
/// <param name="DeliverLabel">Recover: the objective's name on the mission HUD once the cargo is picked up.</param>
public sealed record ObjectiveSpec(
    ObjectiveKind Kind,
    int Seconds = 0,
    ForcePlacement? Place = null,
    double Radius = 0,
    string? Tag = null,
    ForcePlacement? DeliverTo = null,
    string? DeliverLabel = null)
{
    /// <summary>The reach and delivery radius when the content gives none.</summary>
    public const double DefaultRadius = 30;

    /// <summary>Where a recover objective's cargo is delivered when the content doesn't say: the extraction.</summary>
    public static readonly ForcePlacement DefaultDelivery = new(ForcePlacementKind.NearExtraction);

    /// <summary>Hold out for <paramref name="seconds" />.</summary>
    public static ObjectiveSpec Survive(int seconds) => new(ObjectiveKind.Survive, seconds);

    /// <summary>Come within <paramref name="radius" /> of <paramref name="place" />.</summary>
    public static ObjectiveSpec Reach(ForcePlacement place, double radius = DefaultRadius) => new(ObjectiveKind.Reach, Place: place, Radius: radius);

    /// <summary>Destroy the units of the force's spawns tagged <paramref name="tag" />, or its targets for null.</summary>
    public static ObjectiveSpec Destroy(string? tag = null) => new(ObjectiveKind.Destroy, Tag: tag);

    /// <summary>
    ///     Pick up the cargo at <paramref name="place" />, then bring it within <paramref name="radius" /> of
    ///     <paramref name="deliverTo" />, with the HUD name <paramref name="deliverLabel" /> while it is carried.
    /// </summary>
    public static ObjectiveSpec Recover(ForcePlacement place, string deliverLabel, ForcePlacement deliverTo, double radius = DefaultRadius) =>
        new(ObjectiveKind.Recover, Place: place, Radius: radius, DeliverTo: deliverTo, DeliverLabel: deliverLabel);

    /// <summary>The most spots a work objective has.</summary>
    public const int MaxSpots = 4;

    /// <summary>
    ///     How many seconds after it activates it fails unless it is completed, or null for no limit of its own; never with
    ///     survive or protect, which run on a time of their own.
    /// </summary>
    public int? Within { get; init; }

    /// <summary>Reach with <see cref="Seconds" />: whether its time stands still while an enemy unit is within <see cref="Radius" />.</summary>
    public bool Clear { get; init; }

    /// <summary>Work: how many spots it has.</summary>
    public int Sites { get; init; }

    /// <summary>Work: whether one of its spots, not known beforehand, holds what is looked for, which completes it.</summary>
    public bool Find { get; init; }

    /// <summary>Work: the interaction prompt at a spot; null for the objective's label.</summary>
    public string? Prompt { get; init; }

    /// <summary>Work each of <paramref name="sites" /> spots at <paramref name="place" /> for <paramref name="seconds" />.</summary>
    public static ObjectiveSpec Work(ForcePlacement place, int sites, int seconds, string? prompt = null) =>
        new(ObjectiveKind.Work, seconds, place) { Sites = sites, Prompt = prompt };

    /// <summary>Destroy: how many of the units it counts complete it, or null for all of them.</summary>
    public int? Need { get; init; }

    /// <summary>Destroy: when the marks of the units it counts show; null for from the start.</summary>
    public MarkReveal? Reveal { get; init; }

    /// <summary>Destroy: true when each of the units it counts is marked, else one at a time.</summary>
    [JsonIgnore]
    internal bool MarksEach => Need != null || Reveal != null;

    /// <summary>Spare and allies: how many destroyed units fail it.</summary>
    public int Losses { get; init; }

    /// <summary>True when it counts units of the contract's force.</summary>
    [JsonIgnore]
    public bool CountsUnits => Kind is ObjectiveKind.Destroy or ObjectiveKind.Spare;

    /// <summary>True when it needs a number of units rather than whatever its force fields.</summary>
    [JsonIgnore]
    public bool NeedsNumber => Need != null || Kind == ObjectiveKind.Spare;

    /// <summary>The fewest units its force has to field for it: 0 when it counts none.</summary>
    [JsonIgnore]
    public int NeedsUnits => Kind switch { ObjectiveKind.Destroy => Need ?? 1, ObjectiveKind.Spare => Losses, _ => 0 };

    /// <summary>Leave the units tagged <paramref name="tag" /> alone: <paramref name="losses" /> destroyed fail it.</summary>
    public static ObjectiveSpec Spare(string tag, int losses) => new(ObjectiveKind.Spare, Tag: tag) { Losses = losses };

    /// <summary>Bring the contract's allies through: <paramref name="losses" /> destroyed fail it.</summary>
    public static ObjectiveSpec BringAllies(int losses) => new(ObjectiveKind.Allies) { Losses = losses };

    /// <summary>Protect: what it protects and what decides it; null for the other kinds.</summary>
    public ProtectTerms? Protect { get; init; }

    /// <summary>
    ///     Keep the sites of <paramref name="terms" /> from being destroyed. Built sites are placed at
    ///     <paramref name="place" />, or with none at the spawn sectors' defend points nearest the player's unit; a mission
    ///     objective's structures and an escorted unit stay where they are.
    /// </summary>
    public static ObjectiveSpec Protecting(ProtectTerms terms, ForcePlacement? place = null) =>
        new(ObjectiveKind.Protect, Place: terms.Structures == null ? place : null) { Protect = terms };

    /// <summary>Escort: what it escorts and where to; null for the other kinds.</summary>
    public EscortTerms? Escort { get; init; }

    /// <summary>Bring the units of <paramref name="terms" /> home.</summary>
    public static ObjectiveSpec Escorting(EscortTerms terms) => new(ObjectiveKind.Escort) { Escort = terms };

    /// <summary>Rest: whose pieces it counts and beyond what share; null for the other kinds.</summary>
    public RestTerms? Rest { get; init; }

    /// <summary>Collect or destroy the pieces of <paramref name="terms" /> beyond the share.</summary>
    public static ObjectiveSpec Beyond(RestTerms terms) => new(ObjectiveKind.Rest) { Rest = terms };
}

/// <summary>
///     What a protect objective protects and what decides it: it fails once <see cref="Losses" /> of its sites are lost,
///     and completes after <see cref="Seconds" />, once the area is safe (<see cref="UntilCleared" />) or, with neither
///     reached, when the mission is completed with the sites still standing.
/// </summary>
/// <param name="Sites">How many sites the game mode builds; 0 when it protects <paramref name="Structures" /> or a <see cref="Unit" />.</param>
/// <param name="Structures">
///     The mission objective whose targets' objects it protects instead of building sites (the installations of an
///     objective the contract doesn't include), or null.
/// </param>
/// <param name="Health">The health of each built site.</param>
/// <param name="Losses">How many lost sites fail it; null for all of them.</param>
/// <param name="Seconds">How long to hold from when the objective activates, or null.</param>
/// <param name="UntilCleared">True when it completes once the area is safe (<see cref="EnemyForce.AreaSafe" />).</param>
/// <param name="Turrets">
///     The turrets placed at its sites as mission fixtures, from difficulty 1 to 10, for a hold of
///     <see cref="SiteFixtures.ReferenceHoldSeconds" /> (<see cref="SiteTurrets.Count" />); null for none.
/// </param>
/// <param name="Artillery">
///     The artillery pieces placed at its sites as mission fixtures, as <paramref name="Turrets" />
///     (<see cref="SiteArtillery.Count" />); null for none.
/// </param>
public sealed record ProtectTerms(
    int Sites,
    string? Structures = null,
    double Health = ProtectTerms.DefaultHealth,
    int? Losses = 1,
    int? Seconds = null,
    bool UntilCleared = false,
    IntRange? Turrets = null,
    IntRange? Artillery = null)
{
    /// <summary>The health of a built site when the content gives none.</summary>
    public const double DefaultHealth = 600;

    /// <summary>The most sites a protect objective builds.</summary>
    public const int MaxSites = 4;

    /// <summary>The most guns a protect objective has.</summary>
    public const int MaxGuns = 6;

    /// <summary>
    ///     The escort objective of an earlier stage (<see cref="ContractObjective.ToSite" />) whose arrived unit it protects
    ///     instead of sites, or null.
    /// </summary>
    public string? Unit { get; init; }

    /// <summary>
    ///     Where its guns stand on the map as made, cold from the mission's start until the objective activates, then on the
    ///     player's side; null for none.
    /// </summary>
    public IReadOnlyList<ContractSite>? Guns { get; init; }

    /// <summary>True when something before the mission's completion can complete it: <see cref="Seconds" /> or <see cref="UntilCleared" />.</summary>
    [JsonIgnore]
    public bool HasUntil => Seconds != null || UntilCleared;
}
