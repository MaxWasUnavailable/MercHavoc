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
///     outfit remembers one, which the next squad selection starts from and each deployment changes
///     (<see cref="AfterDeploying" />). A squadmate without a pilot is flown by the base crew; the main unit has no pilot.
/// </summary>
public sealed class Squad
{
    /// <summary>
    ///     A squad of <paramref name="main" /> (null for none) and <paramref name="slots" />, the squadmates' slots (null for
    ///     an empty one), each unit once, flown by <paramref name="pilots" /> (pilot ids by unit id), each in the first
    ///     squadmate that has them.
    /// </summary>
    public Squad(int? main, IEnumerable<int?> slots, IReadOnlyDictionary<int, int>? pilots = null)
    {
        Main = main;
        var seen = new HashSet<int>();
        Slots = slots.Where(slot => slot is not { } id || (id != main && seen.Add(id))).ToList();
        Squadmates = Slots.OfType<int>().ToList();
        Pilots = Squadmates.Where(unit => pilots?.ContainsKey(unit) == true)
            .GroupBy(unit => pilots![unit])
            .ToDictionary(units => units.First(), units => units.Key);
    }

    /// <summary>A squad without units.</summary>
    public static Squad Empty { get; } = new(null, []);

    /// <summary>The id of the unit the player controls, or null.</summary>
    public int? Main { get; }

    /// <summary>The unit id in each squadmate's slot, null for an empty one.</summary>
    public IReadOnlyList<int?> Slots { get; }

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
        return new Squad(Main is { } main && OnRoster(main) ? main : null, Slots.Where(slot => slot is not { } id || OnRoster(id)),
            Pilots.Where(seat => company.Pilots.Find(seat.Value) != null).ToDictionary(seat => seat.Key, seat => seat.Value));
    }

    /// <summary>
    ///     The squad to remember in place of this one once <paramref name="deployed" /> went on a contract with
    ///     <paramref name="count" /> slots, the main unit's included. The deployed squad takes those slots, empty ones too;
    ///     the units and pilots of the slots the contract doesn't have stay. A unit or pilot deployed from one of those slots
    ///     swaps places with the one it replaces.
    /// </summary>
    public Squad AfterDeploying(Squad deployed, int count)
    {
        var units = Slots.Prepend(Main).ToList();
        while (units.Count < count)
            units.Add(null);
        var seats = units.Select((unit, slot) => slot == 0 ? null : PilotOf(unit)).ToList();

        var placed = deployed.Slots.Prepend(deployed.Main).ToList();
        for (var slot = 0; slot < count; slot++)
        {
            var unit = slot < placed.Count ? placed[slot] : null;
            var from = unit == null ? -1 : units.IndexOf(unit);
            var replaced = units[slot];
            units[slot] = unit;
            if (from < 0 || from == slot)
                continue;
            units[from] = replaced;
            if (slot != 0)
                (seats[slot], seats[from]) = (seats[from], seats[slot]);
            // A kept slot that swapped with an empty one closes up.
            if (replaced == null && from >= count)
            {
                units.RemoveAt(from);
                seats.RemoveAt(from);
            }
        }

        for (var slot = 1; slot < count; slot++)
        {
            var pilot = deployed.PilotOf(units[slot]);
            var from = pilot == null ? -1 : seats.IndexOf(pilot);
            if (from >= 0)
                seats[from] = seats[slot];
            seats[slot] = pilot;
        }

        return new Squad(units[0], units.Skip(1), Enumerable.Range(1, units.Count - 1).Where(slot => units[slot] != null && seats[slot] != null)
            .ToDictionary(slot => units[slot]!.Value, slot => seats[slot]!.Value));
    }

    private int? PilotOf(int? unitId) => unitId is { } id && Pilots.TryGetValue(id, out var pilot) ? pilot : null;
}
