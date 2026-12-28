using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Core.Squads;

/// <summary>Why a unit can't deploy.</summary>
public enum DeployRefusal
{
    /// <summary>It can.</summary>
    None,

    /// <summary>The outfit has no such unit.</summary>
    NoSuchUnit,

    /// <summary>It is in work on the timeline.</summary>
    InWork,

    /// <summary>It is a wreck waiting for repair.</summary>
    Wrecked
}

/// <summary>
///     A squad of the outfit's units: the main unit the player controls and the squadmates beside it, in slot order. The
///     outfit keeps the last one it deployed, which the next squad selection starts from. A squadmate without a pilot is
///     flown by the base crew; the main unit has no pilot.
/// </summary>
public sealed class Squad
{
    /// <summary>
    ///     A squad of <paramref name="main" /> (null for none) and <paramref name="squadmates" />, each unit once, flown by
    ///     <paramref name="pilots" /> (pilot ids by unit id), each in the first squadmate that has them.
    /// </summary>
    public Squad(int? main, IEnumerable<int> squadmates, IReadOnlyDictionary<int, int>? pilots = null)
    {
        Main = main;
        Squadmates = squadmates.Distinct().Where(id => id != main).ToList();
        Pilots = Squadmates.Where(unit => pilots?.ContainsKey(unit) == true)
            .GroupBy(unit => pilots![unit])
            .ToDictionary(units => units.First(), units => units.Key);
    }

    /// <summary>A squad without units.</summary>
    public static Squad Empty { get; } = new(null, []);

    /// <summary>The id of the unit the player controls, or null.</summary>
    public int? Main { get; }

    /// <summary>The ids of the squadmates, in slot order.</summary>
    public IReadOnlyList<int> Squadmates { get; }

    /// <summary>The ids of the squadmates' pilots, by unit id; a squadmate that isn't there is flown by the base crew.</summary>
    public IReadOnlyDictionary<int, int> Pilots { get; }

    /// <summary>The ids of every unit in the squad, the main unit first.</summary>
    public IEnumerable<int> Units => Main is { } main ? Squadmates.Prepend(main) : Squadmates;

    /// <summary>Who flies the squadmate <paramref name="unitId" />: its pilot, or the base crew of <paramref name="rules" /> without one in <paramref name="company" />.</summary>
    public Crew CrewOf(int unitId, Company company, PilotRules rules) =>
        Crew.Of(Pilots.TryGetValue(unitId, out var pilot) ? company.Pilots.Find(pilot) : null, rules);

    /// <summary>Why the unit <paramref name="unitId" /> can't deploy now, or <see cref="DeployRefusal.None" />.</summary>
    public static DeployRefusal Refusal(Company company, int unitId)
    {
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId);
        if (unit == null)
            return DeployRefusal.NoSuchUnit;
        return company.StateOf(unit).Readiness switch
        {
            UnitReadiness.InWork => DeployRefusal.InWork,
            UnitReadiness.Wreck => DeployRefusal.Wrecked,
            _ => DeployRefusal.None
        };
    }

    /// <summary>This squad without the units and pilots that are no longer on <paramref name="company" />'s rosters (sold, dismissed or lost).</summary>
    public Squad OnRoster(Company company)
    {
        bool OnRoster(int id) => company.Units.Any(u => u.Id == id);
        return new Squad(Main is { } main && OnRoster(main) ? main : null, Squadmates.Where(OnRoster),
            Pilots.Where(seat => company.Pilots.Find(seat.Value) != null).ToDictionary(seat => seat.Key, seat => seat.Value));
    }
}
