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
    Recover
}

/// <summary>An objective the game mode adds to a contract's mission, with its parameters (<see cref="ObjectiveCheck" />).</summary>
/// <param name="Kind">What it asks.</param>
/// <param name="Seconds">Survive: how long to hold out.</param>
/// <param name="Place">
///     Reach: where the place is, in the force placement grammar: a defend point of the spawn sectors (<c>sectors</c>) or of
///     one sector (<c>sector:&lt;name&gt;</c>), a wave area, an objective's position or the extraction. Never
///     <see cref="ForcePlacementKind.NearPlayer" />.
/// </param>
/// <param name="Radius">Reach: how close the player's unit has to come. Recover: how close to the delivery point.</param>
/// <param name="Tag">
///     Destroy: the tag of the force spawns (<see cref="ForceSpawn.Tag" />) whose units it counts; null for the force's
///     targets (<see cref="ForceSpawn.Target" />).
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
}
