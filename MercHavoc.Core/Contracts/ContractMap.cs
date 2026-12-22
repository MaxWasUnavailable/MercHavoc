using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A point on the strategic map, in the map's own units.</summary>
public readonly record struct MapPoint(double X, double Y)
{
    /// <summary>The distance to <paramref name="other" />.</summary>
    public double DistanceTo(MapPoint other) => Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
}

/// <summary>A rectangle on the strategic map, such as a region's label, that pins keep clear of.</summary>
/// <param name="Min">The bottom-left corner.</param>
/// <param name="Max">The top-right corner.</param>
public sealed record MapArea(MapPoint Min, MapPoint Max)
{
    /// <summary>Whether a square of half size <paramref name="halfSize" /> centred on <paramref name="center" /> overlaps the area.</summary>
    public bool Overlaps(MapPoint center, double halfSize) =>
        center.X + halfSize > Min.X && center.X - halfSize < Max.X && center.Y + halfSize > Min.Y && center.Y - halfSize < Max.Y;
}

/// <summary>Where a mission is played: its map and the map's location on the strategic map.</summary>
/// <param name="Map">The game's map asset name; missions on one map share it.</param>
/// <param name="Location">The map's location on the strategic map.</param>
public sealed record MissionSite(string Map, MapPoint Location);

/// <summary>A pin on the strategic map for the board's contracts on one map.</summary>
/// <param name="Map">The game's map asset name.</param>
/// <param name="Location">The map's location on the strategic map.</param>
/// <param name="Position">Where the pin is drawn: the location, or near it when another pin is close.</param>
/// <param name="Contracts">The board indices of the contracts on the map, in board order.</param>
public sealed record ContractPin(string Map, MapPoint Location, MapPoint Position, IReadOnlyList<int> Contracts);

/// <summary>The contract board on the strategic map: the contracts of a region and a pin per map with contracts.</summary>
public static class ContractMap
{
    private const int Directions = 8;
    private const int Rings = 12;

    /// <summary>The board indices of the contracts played on one of <paramref name="missions" /> (mission asset names).</summary>
    public static IReadOnlyList<int> Contracts(IReadOnlyList<Contract> board, IEnumerable<string> missions)
    {
        var names = new HashSet<string>(missions);
        return Enumerable.Range(0, board.Count).Where(i => names.Contains(board[i].Mission)).ToList();
    }

    /// <summary>
    ///     The id of the contract to select among the <paramref name="listed" /> ones: <paramref name="preferred" /> while it
    ///     is one of them, else the first, or null when there are none.
    /// </summary>
    public static string? Selection(IReadOnlyList<Contract> listed, string? preferred) =>
        listed.Any(c => c.Id == preferred) ? preferred : listed.FirstOrDefault()?.Id;

    /// <summary>The region of the <paramref name="listed" /> mission nearest to <paramref name="location" />, or null when none is listed.</summary>
    public static T? RegionOf<T>(MapPoint location, IEnumerable<(T Region, MapPoint Location)> listed) where T : class =>
        listed.OrderBy(m => m.Location.DistanceTo(location)).Select(m => m.Region).FirstOrDefault();

    /// <summary>
    ///     A pin per map with contracts, in the order of each map's first contract; a contract whose mission has no site
    ///     gets none. Each pin, a square as wide as <paramref name="spacing" />, keeps that spacing from the pins before it
    ///     and clear of the <paramref name="blocked" /> areas: it stays on its map's location when it can, else takes the
    ///     nearest free place on rings around it.
    /// </summary>
    public static IReadOnlyList<ContractPin> Pins(
        IReadOnlyList<Contract> board, IReadOnlyDictionary<string, MissionSite> sites, double spacing, IReadOnlyList<MapArea>? blocked = null)
    {
        blocked ??= [];
        var pins = new List<ContractPin>();
        foreach (var map in Enumerable.Range(0, board.Count)
                     .Where(i => sites.ContainsKey(board[i].Mission))
                     .GroupBy(i => sites[board[i].Mission].Map))
        {
            var location = sites[board[map.First()].Mission].Location;
            pins.Add(new ContractPin(map.Key, location, FreePlace(location, pins, blocked, spacing), map.ToList()));
        }

        return pins;
    }

    private static MapPoint FreePlace(MapPoint location, IReadOnlyList<ContractPin> placed, IReadOnlyList<MapArea> blocked, double spacing)
    {
        foreach (var candidate in Candidates(location, spacing))
            if (placed.All(pin => pin.Position.DistanceTo(candidate) >= spacing) && !blocked.Any(area => area.Overlaps(candidate, spacing / 2)))
                return candidate;
        return location;
    }

    // The location, then rings of points around it, each half a spacing further out, starting above it.
    private static IEnumerable<MapPoint> Candidates(MapPoint location, double spacing)
    {
        yield return location;
        for (var ring = 1; ring <= Rings; ring++)
        for (var direction = 0; direction < Directions * ring; direction++)
        {
            var angle = Math.PI / 2 + 2 * Math.PI * direction / (Directions * ring);
            var radius = ring * spacing / 2;
            yield return new MapPoint(location.X + radius * Math.Cos(angle), location.Y + radius * Math.Sin(angle));
        }
    }
}
