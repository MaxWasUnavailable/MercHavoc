using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Core.Squads;

/// <summary>Why a unit can't go into a slot, or a slot can't change.</summary>
public enum SlotRefusal
{
    /// <summary>It can.</summary>
    None,

    /// <summary>The unit can't deploy (<see cref="SquadSlots.Refusal" /> says why).</summary>
    CantDeploy,

    /// <summary>The unit is already in a slot.</summary>
    AlreadyInSquad,

    /// <summary>Every slot is filled.</summary>
    SquadFull,

    /// <summary>There is no such slot.</summary>
    NoSuchSlot
}

/// <summary>Why a pilot can't take a seat.</summary>
public enum SeatRefusal
{
    /// <summary>They can.</summary>
    None,

    /// <summary>The outfit has no such pilot.</summary>
    NoSuchPilot,

    /// <summary>There is no such slot.</summary>
    NoSuchSlot,

    /// <summary>The player flies the main unit.</summary>
    MainUnit,

    /// <summary>The slot has no unit.</summary>
    NoUnit,

    /// <summary>The pilot already has a seat.</summary>
    AlreadySeated,

    /// <summary>Every squadmate has a pilot.</summary>
    NoFreeSeat
}

/// <summary>Whether the slots can deploy now, or why not.</summary>
public enum SquadCheck
{
    /// <summary>They can.</summary>
    Ready,

    /// <summary>The slots no longer match the contract's cap within the outfit's limit.</summary>
    SlotsChanged,

    /// <summary>The first slot is empty.</summary>
    NoMainUnit,

    /// <summary>A unit in the slots can no longer deploy (<see cref="SquadSlots.Refused" />).</summary>
    UnitCantDeploy
}

/// <summary>
///     The slots of the squad being chosen for a contract: the first slot is the main unit the player controls, the others
///     its squadmates. Only units that can deploy go into a slot (<see cref="Squad.Refusal" />), each into one slot at most.
///     The squad deploys once the first slot is filled. A squadmate's slot has a seat beside its unit, for one of the
///     outfit's pilots, each in one seat at most, or else the base crew. Squadmates that swap slots keep their pilots; a
///     pilot whose unit is replaced takes the new one. A unit that comes into an empty seat brings the pilot it last had,
///     if they are free.
/// </summary>
public sealed class SquadSlots
{
    private readonly Company _company;
    private readonly int?[] _slots;
    private readonly int?[] _seats;

    // The pilot each unit last had, by unit id.
    private readonly Dictionary<int, int> _lastPilots = [];

    /// <summary>Empty slots, <paramref name="count" /> of them, for <paramref name="company" />'s units.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There would be no slot.</exception>
    public SquadSlots(Company company, int count)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count), count, "A squad has at least one slot");
        _company = company;
        _slots = new int?[count];
        _seats = new int?[count];
    }

    /// <summary>
    ///     The number of slots for a contract that takes at most <paramref name="contractSquadmates" /> squadmates (null
    ///     for no cap), in an outfit that fields at most <paramref name="squadLimit" /> units: one for the main unit plus
    ///     the squadmates, within the limit, and always one.
    /// </summary>
    public static int CountFor(int? contractSquadmates, int squadLimit) =>
        Math.Max(1, contractSquadmates is { } cap ? Math.Min(squadLimit, cap + 1) : squadLimit);

    /// <summary>
    ///     <paramref name="count" /> slots filled from <paramref name="remembered" />: its main unit in the first slot and its
    ///     squadmates in order, with their pilots, in the next ones, as far as they can deploy now and there are slots. Its
    ///     empty slots stay empty; the squadmates after one that can't deploy move up. A main unit that can't deploy leaves
    ///     the first slot to its stand-in, or empty.
    /// </summary>
    public static SquadSlots Prefill(Company company, int count, Squad remembered)
    {
        var slots = new SquadSlots(company, count);
        foreach (var seat in remembered.Pilots)
            slots._lastPilots[seat.Key] = seat.Value;
        bool CanDeploy(int id) => slots.Refusal(id) == DeployRefusal.None;
        slots._slots[0] = new[] { remembered.Main, remembered.StandIn }.FirstOrDefault(main => main is { } id && CanDeploy(id));
        var next = 1;
        foreach (var slot in remembered.Slots.Where(slot => slot is not { } id || (id != slots._slots[0] && CanDeploy(id))).Take(count - 1))
        {
            if (slot is { } squadmate)
                slots.PutIn(squadmate, next);
            next++;
        }

        return slots;
    }

    /// <summary>The unit id in each slot, null for an empty one; the first is the main unit.</summary>
    public IReadOnlyList<int?> Units => _slots;

    /// <summary>The number of slots.</summary>
    public int Count => _slots.Length;

    /// <summary>True once the first slot holds the main unit, so the squad can deploy.</summary>
    public bool CanDeploy => _slots[0] != null;

    /// <summary>The slot the unit <paramref name="unitId" /> is in, or null.</summary>
    public int? SlotOf(int unitId) => IndexOf(_slots, unitId);

    /// <summary>The pilot in the seat of <paramref name="slot" />, or null for the base crew, the main unit and an empty slot.</summary>
    public Pilot? PilotAt(int slot) => Exists(slot) && _seats[slot] is { } id ? _company.Pilots.Find(id) : null;

    /// <summary>The slot whose seat the pilot <paramref name="pilotId" /> has, or null.</summary>
    public int? SeatOf(int pilotId) => IndexOf(_seats, pilotId);

    /// <summary>Why the unit <paramref name="unitId" /> can't deploy now, or <see cref="DeployRefusal.None" />.</summary>
    public DeployRefusal Refusal(int unitId) => Squad.Refusal(_company, unitId);

    /// <summary>Puts the unit <paramref name="unitId" /> into the first empty slot; returns why not otherwise.</summary>
    public SlotRefusal Fill(int unitId)
    {
        if (Refusal(unitId) != DeployRefusal.None)
            return SlotRefusal.CantDeploy;
        if (SlotOf(unitId) != null)
            return SlotRefusal.AlreadyInSquad;
        var empty = Array.IndexOf(_slots, null);
        if (empty < 0)
            return SlotRefusal.SquadFull;
        PutIn(unitId, empty);
        return SlotRefusal.None;
    }

    /// <summary>
    ///     Puts the unit <paramref name="unitId" /> into <paramref name="slot" />. A unit already in another slot swaps
    ///     places with the slot's unit; otherwise it replaces it. Returns why not if it can't.
    /// </summary>
    public SlotRefusal Place(int unitId, int slot)
    {
        if (!Exists(slot))
            return SlotRefusal.NoSuchSlot;
        if (Refusal(unitId) != DeployRefusal.None)
            return SlotRefusal.CantDeploy;
        if (SlotOf(unitId) is { } from)
            return Swap(from, slot);
        PutIn(unitId, slot);
        return SlotRefusal.None;
    }

    /// <summary>Swaps the units of slots <paramref name="from" /> and <paramref name="to" />, empty ones included.</summary>
    public SlotRefusal Swap(int from, int to)
    {
        if (!Exists(from) || !Exists(to))
            return SlotRefusal.NoSuchSlot;
        (_slots[from], _slots[to]) = (_slots[to], _slots[from]);
        if (from != 0 && to != 0)
            (_seats[from], _seats[to]) = (_seats[to], _seats[from]);
        SettleSeat(from);
        SettleSeat(to);
        return SlotRefusal.None;
    }

    /// <summary>Empties <paramref name="slot" /> and its seat.</summary>
    public SlotRefusal Empty(int slot)
    {
        if (!Exists(slot))
            return SlotRefusal.NoSuchSlot;
        _slots[slot] = null;
        SettleSeat(slot);
        return SlotRefusal.None;
    }

    /// <summary>Puts the pilot <paramref name="pilotId" /> into the first squadmate's seat without one; returns why not otherwise.</summary>
    public SeatRefusal FillSeat(int pilotId)
    {
        if (_company.Pilots.Find(pilotId) == null)
            return SeatRefusal.NoSuchPilot;
        if (SeatOf(pilotId) != null)
            return SeatRefusal.AlreadySeated;
        var free = Enumerable.Range(1, Count - 1).Where(slot => _slots[slot] != null && PilotAt(slot) == null).Cast<int?>().FirstOrDefault();
        return free is { } seat ? Seat(pilotId, seat) : SeatRefusal.NoFreeSeat;
    }

    /// <summary>
    ///     Puts the pilot <paramref name="pilotId" /> into the seat of <paramref name="slot" />. A pilot in another seat swaps
    ///     places with the one there; otherwise they replace them. Returns why not if they can't.
    /// </summary>
    public SeatRefusal Seat(int pilotId, int slot)
    {
        if (_company.Pilots.Find(pilotId) == null)
            return SeatRefusal.NoSuchPilot;
        if (SeatRefused(slot) is var refusal && refusal != SeatRefusal.None)
            return refusal;
        if (SeatOf(pilotId) is { } from)
            SetSeat(from, _seats[slot]);
        SetSeat(slot, pilotId);
        return SeatRefusal.None;
    }

    /// <summary>Gives the seat of <paramref name="slot" /> to the base crew; returns why not if it has no seat.</summary>
    public SeatRefusal EmptySeat(int slot)
    {
        var refusal = SeatRefused(slot);
        if (refusal == SeatRefusal.None)
            SetSeat(slot, null);
        return refusal;
    }

    /// <summary>
    ///     Whether the slots can deploy now for a contract that takes at most <paramref name="contractSquadmates" />
    ///     squadmates in an outfit that fields at most <paramref name="squadLimit" /> units: their number still matches
    ///     (<see cref="CountFor" />), the first slot is filled, and every unit in them can deploy. Changes nothing.
    /// </summary>
    public SquadCheck Check(int? contractSquadmates, int squadLimit) =>
        Count != CountFor(contractSquadmates, squadLimit) ? SquadCheck.SlotsChanged
        : !CanDeploy ? SquadCheck.NoMainUnit
        : Refused().Count > 0 ? SquadCheck.UnitCantDeploy
        : SquadCheck.Ready;

    /// <summary>The units in the slots that can't deploy now (their state changed after they were placed), with why.</summary>
    public IReadOnlyList<(int UnitId, DeployRefusal Refusal)> Refused() =>
        _slots.OfType<int>().Select(id => (id, Refusal(id))).Where(r => r.Item2 != DeployRefusal.None).ToList();

    /// <summary>The squad the slots hold: the first slot's unit as the main unit, the others as squadmates in slot order with their pilots.</summary>
    public Squad ToSquad() => new(_slots[0], _slots.Skip(1).Where(unit => unit != null),
        Enumerable.Range(1, Count - 1).Where(slot => PilotAt(slot) != null).ToDictionary(slot => _slots[slot]!.Value, slot => _seats[slot]!.Value));

    // Puts a unit that is in no slot into one, whose pilot stays.
    private void PutIn(int unitId, int slot)
    {
        _slots[slot] = unitId;
        SettleSeat(slot);
    }

    // Matches the seat of a slot to the unit that is in it now: without a unit nobody has it, and an empty one goes to the
    // pilot the unit last had, whom it keeps remembering while they sit elsewhere.
    private void SettleSeat(int slot)
    {
        if (slot == 0)
            return;
        if (_slots[slot] is not { } unit)
            _seats[slot] = null;
        else if (PilotAt(slot) == null)
            _seats[slot] = _lastPilots.TryGetValue(unit, out var pilot) && SeatOf(pilot) == null && _company.Pilots.Find(pilot) != null ? pilot : null;
        else
            _lastPilots[unit] = _seats[slot]!.Value;
    }

    private void SetSeat(int slot, int? pilotId)
    {
        _seats[slot] = pilotId;
        var unit = _slots[slot]!.Value;
        if (pilotId is { } id)
            _lastPilots[unit] = id;
        else
            _lastPilots.Remove(unit);
    }

    private SeatRefusal SeatRefused(int slot) =>
        !Exists(slot) ? SeatRefusal.NoSuchSlot
        : slot == 0 ? SeatRefusal.MainUnit
        : _slots[slot] == null ? SeatRefusal.NoUnit
        : SeatRefusal.None;

    private bool Exists(int slot) => slot >= 0 && slot < _slots.Length;

    private static int? IndexOf(int?[] slots, int id)
    {
        var slot = Array.IndexOf(slots, id);
        return slot < 0 ? null : slot;
    }
}
