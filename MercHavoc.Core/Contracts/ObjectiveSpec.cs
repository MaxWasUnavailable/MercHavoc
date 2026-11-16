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
    Reach
}

/// <summary>An objective the game mode adds to a contract's mission, with its parameters (<see cref="ObjectiveCheck" />).</summary>
/// <param name="Kind">What it asks.</param>
/// <param name="Seconds">Survive: how long to hold out.</param>
/// <param name="Place">
///     Reach: where the place is, in the force placement grammar: a defend point of the spawn sectors (<c>sectors</c>) or of
///     one sector (<c>sector:&lt;name&gt;</c>), a wave area, an objective's position or the extraction. Never
///     <see cref="ForcePlacementKind.NearPlayer" />.
/// </param>
/// <param name="Radius">Reach: how close the player's unit has to come.</param>
public sealed record ObjectiveSpec(ObjectiveKind Kind, int Seconds = 0, ForcePlacement? Place = null, double Radius = 0)
{
    /// <summary>The reach radius when the content gives none.</summary>
    public const double DefaultRadius = 30;

    /// <summary>Hold out for <paramref name="seconds" />.</summary>
    public static ObjectiveSpec Survive(int seconds) => new(ObjectiveKind.Survive, seconds);

    /// <summary>Come within <paramref name="radius" /> of <paramref name="place" />.</summary>
    public static ObjectiveSpec Reach(ForcePlacement place, double radius = DefaultRadius) => new(ObjectiveKind.Reach, Place: place, Radius: radius);
}
