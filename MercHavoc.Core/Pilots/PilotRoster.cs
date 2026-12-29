using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Pilots;

/// <summary>A pilot killed in a contract.</summary>
/// <param name="Pilot">The pilot as they last were.</param>
/// <param name="Date">The day.</param>
/// <param name="Unit">The unit they flew, as it was shown then.</param>
public sealed record LostPilot(Pilot Pilot, CalendarDate Date, string Unit);

/// <summary>An outfit's pilots, the ones it lost and the candidates for hire.</summary>
public sealed class PilotRoster
{
    private readonly List<Pilot> _pilots;
    private readonly List<LostPilot> _lost;

    /// <summary>Restores a roster from its parts; without any it is a new outfit's, with nobody on it.</summary>
    /// <exception cref="ArgumentException">Two pilots share an id, or the next id isn't above every pilot's.</exception>
    public PilotRoster(IEnumerable<Pilot>? pilots = null, int nextId = 1, IEnumerable<LostPilot>? lost = null, HiringList? hiring = null)
    {
        _pilots = (pilots ?? []).ToList();
        _lost = (lost ?? []).ToList();
        Hiring = hiring ?? new HiringList();
        NextId = nextId;

        var ids = _pilots.Concat(_lost.Select(dead => dead.Pilot)).Select(pilot => pilot.Id).ToList();
        if (ids.GroupBy(id => id).FirstOrDefault(group => group.Count() > 1) is { } shared)
            throw new ArgumentException($"Pilot id {shared.Key} is used more than once", nameof(pilots));
        if (ids.Any(id => id >= nextId))
            throw new ArgumentException($"The next pilot id {nextId} must be above the highest pilot id {ids.Max()}", nameof(nextId));
    }

    /// <summary>The pilots, in the order they joined.</summary>
    public IReadOnlyList<Pilot> Pilots => _pilots;

    /// <summary>The pilots killed, in the order they were.</summary>
    public IReadOnlyList<LostPilot> Lost => _lost;

    /// <summary>The candidates for hire.</summary>
    public HiringList Hiring { get; }

    /// <summary>The id the next pilot gets.</summary>
    public int NextId { get; private set; }

    /// <summary>The family names the outfit's pilots, its dead and <paramref name="others" /> have.</summary>
    internal HashSet<string> FamilyNames(IEnumerable<PilotProfile>? others = null) => new(
        _pilots.Concat(_lost.Select(dead => dead.Pilot)).Select(pilot => pilot.Profile).Concat(others ?? []).Select(profile => profile.Family),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>The pilot with id <paramref name="pilotId" />, or null if the outfit has no such pilot.</summary>
    public Pilot? Find(int pilotId) => _pilots.FirstOrDefault(pilot => pilot.Id == pilotId);

    /// <summary>The pilot with id <paramref name="pilotId" />, among the lost too, or null if there is no such pilot.</summary>
    public Pilot? FindAny(int pilotId) => Find(pilotId) ?? _lost.FirstOrDefault(dead => dead.Pilot.Id == pilotId)?.Pilot;

    /// <summary>The pilot with id <paramref name="pilotId" />.</summary>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    public Pilot Get(int pilotId) => Find(pilotId) ?? throw new ArgumentException($"The outfit has no pilot #{pilotId}", nameof(pilotId));

    /// <summary>Adds a pilot who is <paramref name="profile" /> and joins on <paramref name="hired" />.</summary>
    internal Pilot Add(PilotProfile profile, CalendarDate hired)
    {
        var pilot = new Pilot(NextId++, profile, hired);
        _pilots.Add(pilot);
        return pilot;
    }

    /// <summary>Takes the pilot <paramref name="pilotId" /> off the roster.</summary>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    internal Pilot Remove(int pilotId)
    {
        var pilot = Get(pilotId);
        _pilots.Remove(pilot);
        return pilot;
    }

    /// <summary>Moves the pilot <paramref name="pilotId" />, killed on <paramref name="date" /> in <paramref name="unit" />, to the lost.</summary>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    internal LostPilot Lose(int pilotId, CalendarDate date, string unit)
    {
        var lost = new LostPilot(Remove(pilotId), date, unit);
        _lost.Add(lost);
        return lost;
    }
}
