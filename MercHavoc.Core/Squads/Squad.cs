using System;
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
    ///     an empty one), each unit once, flown by <paramref name="pilots" /> (pilot ids by unit id), with
    ///     <paramref name="standIn" /> for the main unit.
    /// </summary>
    public Squad(int? main, IEnumerable<int?> slots, IReadOnlyDictionary<int, int>? pilots = null, int? standIn = null)
    {
        Main = main;
        StandIn = standIn;
        var seen = new HashSet<int>();
        Slots = slots.Where(slot => slot is not { } id || (id != main && seen.Add(id))).ToList();
        Squadmates = Slots.OfType<int>().ToList();
        Pilots = Squadmates.Where(unit => pilots?.ContainsKey(unit) == true).ToDictionary(unit => unit, unit => pilots![unit]);
    }

    /// <summary>A squad without units.</summary>
    public static Squad Empty { get; } = new(null, []);

    /// <summary>The id of the unit the player controls, or null.</summary>
    public int? Main { get; }

    /// <summary>
    ///     The id of the unit a remembered squad has as its main unit while its own can't deploy, or null. It can be a
    ///     squadmate too, which keeps its slot.
    /// </summary>
    public int? StandIn { get; }

    /// <summary>The unit id in each squadmate's slot, null for an empty one.</summary>
    public IReadOnlyList<int?> Slots { get; }

    /// <summary>The ids of the squadmates, in slot order.</summary>
    public IReadOnlyList<int> Squadmates { get; }

    /// <summary>
    ///     The ids of the squadmates' pilots, by unit id; a squadmate that isn't there is flown by the base crew. In a
    ///     remembered squad a pilot can have two: a unit that can't deploy and the one they fly meanwhile.
    /// </summary>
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

    /// <summary>
    ///     The id of the squadmate the pilot <paramref name="pilotId" /> flies, or null for none: the first of theirs in slot
    ///     order that can deploy, or else the first.
    /// </summary>
    public int? UnitOf(int pilotId, Company company) =>
        Squadmates.Where(unit => PilotOf(unit) == pilotId).OrderBy(unit => Refusal(company, unit) != DeployRefusal.None).Cast<int?>().FirstOrDefault();

    /// <summary>This squad without the units and pilots that are no longer on <paramref name="company" />'s rosters (sold, dismissed or lost).</summary>
    public Squad OnRoster(Company company)
    {
        int? Kept(int? id) => company.Units.Any(u => u.Id == id) ? id : null;
        return new Squad(Kept(Main), Slots.Where(slot => slot == null || Kept(slot) != null),
            Pilots.Where(seat => company.Pilots.Find(seat.Value) != null).ToDictionary(seat => seat.Key, seat => seat.Value), Kept(StandIn));
    }

    /// <summary>
    ///     The squad to remember in place of this one once <paramref name="deployed" /> went on a contract with
    ///     <paramref name="count" /> slots, the main unit's included.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The deployed squadmates take the slots the contract has; a full one closes the gaps between them. The units and pilots of the slots it
    ///         doesn't have stay. A unit or pilot deployed from one of those slots swaps places with the one it replaces.
    ///     </para>
    ///     <para>
    ///         The main unit is that of the last contract with as many slots as <paramref name="company" />'s squad limit. A
    ///         squadmate deployed in its place on a contract with fewer keeps its own slot.
    ///     </para>
    ///     <para>
    ///         A unit that can't deploy, in work or a wreck, keeps its slot and its pilot. The units after it move up
    ///         meanwhile. With more units than slots the last to join come last, so they are left out once it can deploy. Its
    ///         pilot swaps seats with a pilot they replaced.
    ///     </para>
    /// </remarks>
    public Squad AfterDeploying(Squad deployed, int count, Company company)
    {
        bool CanDeploy(int? unit) => unit is { } id && Refusal(company, id) == DeployRefusal.None;
        var mainIsOut = Main != null && !CanDeploy(Main);
        var keepsMain = Main != null && deployed.Main != Main && (mainIsOut || count < company.SquadLimit);
        var main = keepsMain ? Main : deployed.Main;
        // Where the usual main unit went as a squadmate, the one deployed in its place has that slot.
        var placed = deployed.Slots.Select(unit => unit == main ? deployed.Main : unit).Prepend(main).ToList();
        var pilots = deployed.Slots.Select(deployed.PilotOf).Prepend(null).ToList();

        bool IsKept(int? unit) => unit != null && !placed.Contains(unit) && (unit == deployed.Main || !CanDeploy(unit));
        var kept = Slots.Select((unit, place) => (Unit: unit, Place: place)).Where(slot => IsKept(slot.Unit)).ToList();

        // The slots as the selection opened with them, then the kept ones.
        var units = Slots.Where(unit => !IsKept(unit)).Prepend(Main).ToList();
        while (units.Count < count)
            units.Add(null);
        units.AddRange(kept.Select(slot => slot.Unit));
        var seats = units.Select((unit, slot) => slot == 0 ? null : PilotOf(unit)).ToList();
        PlaceUnits(units, seats, placed, count);
        SeatPilots(seats, pilots, count);

        var slots = units.Skip(1).Where(unit => !IsKept(unit)).ToList();
        foreach (var (unit, place) in kept)
            slots.Insert(Math.Min(place, slots.Count), unit);
        if (kept.Count > 0)
            slots = LastToJoinLast(slots, company.SquadLimit - 1);

        return new Squad(main, slots, Enumerable.Range(1, units.Count - 1).Where(slot => units[slot] != null && seats[slot] != null)
            .ToDictionary(slot => units[slot]!.Value, slot => seats[slot]!.Value), mainIsOut ? deployed.Main : null);
    }

    // Puts the placed units into the first slots. One from another slot swaps with the unit it replaces, between squadmates
    // with its pilot too.
    private static void PlaceUnits(List<int?> units, List<int?> seats, IReadOnlyList<int?> placed, int count)
    {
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
            // A slot the contract doesn't have closes up when it swapped with an empty one.
            if (replaced == null && from >= count)
            {
                units.RemoveAt(from);
                seats.RemoveAt(from);
            }
        }
    }

    // Seats the pilots of the first slots. One from the seat of a slot the contract doesn't have swaps with the pilot they
    // replace, and has that seat too when they replace nobody.
    private static void SeatPilots(List<int?> seats, IReadOnlyList<int?> pilots, int count)
    {
        for (var slot = 1; slot < count; slot++)
        {
            var pilot = slot < pilots.Count ? pilots[slot] : null;
            var from = pilot == null ? -1 : seats.IndexOf(pilot);
            if (from >= 0 && (from < count || seats[slot] != null))
                seats[from] = seats[slot];
            seats[slot] = pilot;
        }
    }

    // The slots with the surplus over size moved to the end: the last of those that aren't among this squad's first ones.
    private List<int?> LastToJoinLast(IReadOnlyList<int?> slots, int size)
    {
        var usual = Slots.Take(size).Where(unit => unit != null).ToList();
        var surplus = Enumerable.Range(0, slots.Count).Where(place => !usual.Contains(slots[place])).TakeLast(Math.Max(0, slots.Count - size)).ToList();
        return slots.Where((_, place) => !surplus.Contains(place)).Concat(surplus.Select(place => slots[place])).ToList();
    }

    private int? PilotOf(int? unitId) => unitId is { } id && Pilots.TryGetValue(id, out var pilot) ? pilot : null;
}
