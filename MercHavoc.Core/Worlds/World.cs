using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;

namespace MercHavoc.Core.Worlds;

/// <summary>
///     The strategic map as content: its sectors, as an outfit is founded, the maps that lie in them and the legs between
///     them. Distance is in days: the shortest way over the legs, 0 within a sector.
/// </summary>
public sealed class World
{
    // By sector id, the shortest way from it to every other: its days and the leg it ends with, null for the sector itself.
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, (int Days, WorldLeg? Last)>> _shortest;

    /// <summary>
    ///     A world of <paramref name="sectors" /> held by <paramref name="holders" />, joined by <paramref name="legs" />,
    ///     which reach every sector; a new outfit stands in <paramref name="start" />. The holders fight by <paramref name="war" />.
    /// </summary>
    public World(IReadOnlyList<Holder> holders, IReadOnlyList<Sector> sectors, IReadOnlyList<WorldLeg> legs, Sector start, WarRules war)
    {
        if (Unreached(sectors, legs).FirstOrDefault() is { } unreached)
            throw new ArgumentException($"No leg reaches sector '{unreached.Id}'", nameof(legs));
        Holders = holders;
        Sectors = sectors;
        Legs = legs;
        Start = start;
        War = war;
        Founding = sectors.ToDictionary(s => s.Id, s => new SectorState(s, s.Holder, s.Contest));
        _shortest = sectors.ToDictionary(from => from.Id, from => Shortest(from, legs));
    }

    /// <summary>Who can hold sectors.</summary>
    public IReadOnlyList<Holder> Holders { get; }

    /// <summary>The sectors.</summary>
    public IReadOnlyList<Sector> Sectors { get; }

    /// <summary>Who holds and attacks each sector as an outfit is founded, by sector id.</summary>
    public IReadOnlyDictionary<string, SectorState> Founding { get; }

    /// <summary>The legs between sectors.</summary>
    public IReadOnlyList<WorldLeg> Legs { get; }

    /// <summary>The sector a new outfit stands in.</summary>
    public Sector Start { get; }

    /// <summary>How the war over the sectors goes.</summary>
    public WarRules War { get; }

    /// <summary>How often encounters come up; never if left out.</summary>
    public EncounterRules Encounters { get; init; } = EncounterRules.None;

    /// <summary>The sector with <paramref name="id" />, or null.</summary>
    public Sector? Sector(string id) => Sectors.FirstOrDefault(s => s.Id == id);

    /// <summary>The holder with <paramref name="id" />, or null.</summary>
    public Holder? Holder(string id) => Holders.FirstOrDefault(h => h.Id == id);

    /// <summary>The sectors a leg joins to <paramref name="sector" />.</summary>
    public IEnumerable<Sector> NextTo(Sector sector) => Legs.Where(l => l.Joins(sector)).Select(l => l.Other(sector));

    /// <summary>The holder the faction <paramref name="factionId" /> belongs to, or null for a faction that holds nothing.</summary>
    public Holder? HolderOf(string factionId) => Holders.FirstOrDefault(h => h.Includes(factionId));

    /// <summary>
    ///     The sector the map <paramref name="map" /> lies in, or for a hand-made one <paramref name="layout" />; null for a map
    ///     without a place.
    /// </summary>
    public Sector? SectorOf(string map, string? layout) => Sectors.FirstOrDefault(s => PlaceIn(s, map, layout) != null);

    /// <summary>Where the map <paramref name="map" />, or the hand-made one <paramref name="layout" />, lies; null for a map without a place.</summary>
    public SectorPlace? PlaceOf(string map, string? layout) => Sectors.Select(s => PlaceIn(s, map, layout)).FirstOrDefault(p => p != null);

    /// <summary>The days from <paramref name="from" /> to <paramref name="to" />.</summary>
    public int Days(Sector from, Sector to) => _shortest[from.Id][to.Id].Days;

    /// <summary>
    ///     The shortest way from the stand of <paramref name="from" /> to the one of <paramref name="to" />, or to
    ///     <paramref name="end" /> in it, such as a map's place, for which it leaves the last leg where that is nearest. The way
    ///     back is the same one.
    /// </summary>
    public Way Way(Sector from, Sector to, MapPoint? end = null)
    {
        // Two ways can be equally short: both directions are looked up from the sector listed first, so they find the same one.
        var (first, last) = Sectors.First(s => s.Id == from.Id || s.Id == to.Id).Id == from.Id ? (from, to) : (to, from);
        var sectors = new List<Sector> { last };
        var legs = new List<WorldLeg>();
        while (_shortest[first.Id][sectors[sectors.Count - 1].Id].Last is { } leg)
        {
            sectors.Add(leg.Other(sectors[sectors.Count - 1]));
            legs.Add(leg);
        }

        if (last.Id == to.Id)
        {
            sectors.Reverse();
            legs.Reverse();
        }

        var stretches = legs.Select((leg, i) => StretchOf(leg, sectors[i])).ToList();
        if (stretches.Count == 0)
            stretches.Add(new Way.Stretch([from.Stand, end ?? to.Stand], 0));
        else if (end is { } place)
            stretches[stretches.Count - 1] = stretches[stretches.Count - 1].LeavingFor(place);
        return new Way(sectors, stretches);
    }

    /// <summary>The sectors that <paramref name="legs" /> don't join to the first of <paramref name="sectors" />.</summary>
    internal static IEnumerable<Sector> Unreached(IReadOnlyList<Sector> sectors, IReadOnlyList<WorldLeg> legs)
    {
        var reached = sectors.Count == 0 ? null : Shortest(sectors[0], legs);
        return sectors.Where(s => !reached!.ContainsKey(s.Id));
    }

    private static Way.Stretch StretchOf(WorldLeg leg, Sector from)
    {
        MapPoint[] line = [from.Stand, .. leg.PointsFrom(from), leg.Other(from).Stand];
        return leg.Water ? Worlds.Way.Stretch.OverWater(line, leg.Days) : new Way.Stretch(line, leg.Days);
    }

    private static SectorPlace? PlaceIn(Sector sector, string map, string? layout) =>
        sector.Places.FirstOrDefault(p => layout == null ? p.Layout == null && p.Map == map : p.Layout == layout);

    // The nearest sector that is still open is the next one, as no way over another can be shorter.
    private static IReadOnlyDictionary<string, (int Days, WorldLeg? Last)> Shortest(Sector from, IReadOnlyList<WorldLeg> legs)
    {
        var found = new Dictionary<string, (int Days, WorldLeg? Last)> { [from.Id] = (0, null) };
        var open = new List<Sector> { from };
        while (open.Count > 0)
        {
            var at = open.OrderBy(s => found[s.Id].Days).First();
            open.Remove(at);
            foreach (var leg in legs.Where(l => l.Joins(at)))
            {
                var next = leg.Other(at);
                var days = found[at.Id].Days + leg.Days;
                if (found.TryGetValue(next.Id, out var known) && known.Days <= days)
                    continue;
                if (open.All(s => s.Id != next.Id))
                    open.Add(next);
                found[next.Id] = (days, leg);
            }
        }

        return found;
    }
}
