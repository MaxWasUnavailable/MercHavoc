using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;

namespace MercHavoc.Core.Worlds;

/// <summary>A side that holds sectors: the factions with the same <see cref="Faction.Holds" />.</summary>
/// <param name="Id">Its content id.</param>
/// <param name="Factions">Its factions; one, but for HIVE.</param>
public sealed record Holder(string Id, IReadOnlyList<Faction> Factions)
{
    /// <summary>Its name as a label: its faction's (<see cref="Faction.Label" />), or the short name its factions share.</summary>
    public string Label => Factions.Count > 1 && Factions[0].Short is { } shared ? shared : Factions[0].Label;

    /// <summary>The colour of its sectors, as <c>#RRGGBB</c>.</summary>
    public string Colour => Factions[0].Colour!;

    /// <summary>Its colour in the stripes of contested sectors and behind its emblem, as <c>#RRGGBB</c>.</summary>
    public string Stripe => Factions[0].Stripe!;

    /// <summary>Its emblem.</summary>
    public Emblem Emblem => Factions[0].Emblem!;

    /// <summary>True when one of its factions is <paramref name="factionId" />.</summary>
    public bool Includes(string factionId) => Factions.Any(f => f.Id == factionId);

    /// <summary>True when one of its factions is hostile to one of <paramref name="other" />'s, or the other way round.</summary>
    public bool IsHostileTo(Holder other) => Factions.Any(mine => other.Factions.Any(their => mine.IsHostileTo(their.Id) || their.IsHostileTo(mine.Id)));
}

/// <summary>An attack on a sector.</summary>
/// <param name="By">Who attacks it.</param>
/// <param name="Front">How many of the front's <see cref="Segments" /> are in the holder's hands, from 1 to one less than all.</param>
public sealed record SectorContest(Holder By, int Front)
{
    /// <summary>The segments of a front.</summary>
    public const int Segments = 10;
}

/// <summary>Where a map lies on the strategic map.</summary>
/// <param name="Map">The map's name, as contracts have it.</param>
/// <param name="Layout">The id of the hand-made map (<see cref="Maps.MapLayout" />), or null for one of the game's.</param>
/// <param name="At">Where it lies.</param>
public sealed record SectorPlace(string Map, string? Layout, MapPoint At);

/// <summary>A sector of the strategic map, as an outfit is founded.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Name">Name for the player.</param>
/// <param name="Biome">Its landscape (<see cref="Biomes" />).</param>
/// <param name="Holder">Who holds it.</param>
/// <param name="Home">True when it is its holder's home, which never changes hands.</param>
/// <param name="Contest">The attack on it, or null for none.</param>
/// <param name="Areas">A point inside each area of the map's outlines that belongs to it.</param>
/// <param name="Label">The centre of its name.</param>
/// <param name="Stand">Where the outfit's walker stands in it.</param>
/// <param name="Places">The maps that lie in it.</param>
public sealed record Sector(
    string Id,
    string Name,
    string Biome,
    Holder Holder,
    bool Home,
    SectorContest? Contest,
    IReadOnlyList<MapPoint> Areas,
    MapPoint Label,
    MapPoint Stand,
    IReadOnlyList<SectorPlace> Places)
{
    /// <summary>The landscapes a sector can have.</summary>
    public static readonly IReadOnlyList<string> Biomes = ["forest", "desert", "snow", "city"];

    /// <summary>What its market has more or less of.</summary>
    public SectorMarket Market { get; init; } = SectorMarket.Plain;
}

/// <summary>A leg between two sectors, travelled in either direction.</summary>
/// <param name="From">The sector it starts in.</param>
/// <param name="To">The sector it ends in.</param>
/// <param name="Days">The days it takes.</param>
/// <param name="Points">
///     Its points between the two stands (<see cref="Sector.Stand" />), from the first to the second; over water the first and
///     the last are the shores.
/// </param>
public sealed record WorldLeg(Sector From, Sector To, int Days, IReadOnlyList<MapPoint> Points)
{
    /// <summary>True when it leads over water, from shore to shore; a bridge is land.</summary>
    public bool Water { get; init; }

    /// <summary>True when it starts or ends in <paramref name="sector" />.</summary>
    public bool Joins(Sector sector) => From.Id == sector.Id || To.Id == sector.Id;

    /// <summary>The sector at its other end than <paramref name="sector" />.</summary>
    public Sector Other(Sector sector) => From.Id == sector.Id ? To : From;

    /// <summary><see cref="Points" /> as travelled from <paramref name="sector" />.</summary>
    public IEnumerable<MapPoint> PointsFrom(Sector sector) => From.Id == sector.Id ? Points : Points.Reverse();
}
