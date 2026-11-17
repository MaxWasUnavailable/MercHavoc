using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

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
///     The squad deploys once the first slot is filled.
/// </summary>
public sealed class SquadSlots
{
    private readonly Company _company;
    private readonly int?[] _slots;

    /// <summary>Empty slots, <paramref name="count" /> of them, for <paramref name="company" />'s units.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There would be no slot.</exception>
    public SquadSlots(Company company, int count)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count), count, "A squad has at least one slot");
        _company = company;
        _slots = new int?[count];
    }

    /// <summary>
    ///     The number of slots for a contract that takes at most <paramref name="contractSquadmates" /> squadmates (null
    ///     for no cap), in an outfit that fields at most <paramref name="squadLimit" /> units: one for the main unit plus
    ///     the squadmates, within the limit, and always one.
    /// </summary>
    public static int CountFor(int? contractSquadmates, int squadLimit) =>
        Math.Max(1, contractSquadmates is { } cap ? Math.Min(squadLimit, cap + 1) : squadLimit);

    /// <summary>
    ///     <paramref name="count" /> slots filled from <paramref name="last" />, the squad deployed last: its main unit in
    ///     the first slot and its squadmates in order in the next ones, as far as they can deploy now and there are slots.
    ///     A main unit that can't deploy leaves the first slot empty.
    /// </summary>
    public static SquadSlots Prefill(Company company, int count, Squad last)
    {
        var slots = new SquadSlots(company, count);
        if (last.Main is { } main && slots.Refusal(main) == DeployRefusal.None)
            slots._slots[0] = main;
        var next = 1;
        foreach (var squadmate in last.Squadmates.Where(id => slots.Refusal(id) == DeployRefusal.None))
        {
            if (next >= count)
                break;
            slots._slots[next++] = squadmate;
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
    public int? SlotOf(int unitId)
    {
        var slot = Array.IndexOf(_slots, unitId);
        return slot < 0 ? null : slot;
    }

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
        _slots[empty] = unitId;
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
        _slots[slot] = unitId;
        return SlotRefusal.None;
    }

    /// <summary>Swaps the units of slots <paramref name="from" /> and <paramref name="to" />, empty ones included.</summary>
    public SlotRefusal Swap(int from, int to)
    {
        if (!Exists(from) || !Exists(to))
            return SlotRefusal.NoSuchSlot;
        (_slots[from], _slots[to]) = (_slots[to], _slots[from]);
        return SlotRefusal.None;
    }

    /// <summary>Empties <paramref name="slot" />.</summary>
    public SlotRefusal Empty(int slot)
    {
        if (!Exists(slot))
            return SlotRefusal.NoSuchSlot;
        _slots[slot] = null;
        return SlotRefusal.None;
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

    /// <summary>The squad the slots hold: the first slot's unit as the main unit, the others as squadmates in slot order.</summary>
    public Squad ToSquad() => new(_slots[0], _slots.Skip(1).OfType<int>());

    private bool Exists(int slot) => slot >= 0 && slot < _slots.Length;
}
