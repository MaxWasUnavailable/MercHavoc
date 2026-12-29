using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.Units;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.Deployment;

/// <summary>The roster's movement filter on the squad selection.</summary>
internal enum RosterFilter
{
    All,
    Walker,
    Wheeled,
    Tracked,
    Hover
}

/// <summary>A unit on the squad selection's roster.</summary>
internal sealed class RosterEntry(UnitInstance unit, DeployRefusal refusal, int? slot, int? value, MovementKind movement)
{
    /// <summary>The unit.</summary>
    public UnitInstance Unit { get; } = unit;

    /// <summary>Why it can't deploy, or <see cref="DeployRefusal.None" />.</summary>
    public DeployRefusal Refusal { get; } = refusal;

    /// <summary>The slot it is in, or null.</summary>
    public int? Slot { get; } = slot;

    /// <summary>What it is worth at market prices, or null when the market doesn't trade its chassis.</summary>
    public int? Value { get; } = value;

    /// <summary>How its chassis moves.</summary>
    public MovementKind Movement { get; } = movement;

    /// <summary>Its threat, from its value as the threat of a force's vehicle is (<see cref="PriceThreat" />), or null.</summary>
    public int? Threat => Value is { } value ? PriceThreat.Of(value) : null;
}

/// <summary>What is dragged on the squad selection: a roster unit, a filled slot's unit, a pilot or the base crew.</summary>
internal sealed class DragSource
{
    private DragSource()
    {
    }

    /// <summary>The base crew.</summary>
    public static DragSource BaseCrew { get; } = new();

    /// <summary>The roster unit dragged, or null.</summary>
    public int? UnitId { get; private init; }

    /// <summary>The slot whose unit is dragged, or null.</summary>
    public int? Slot { get; private init; }

    /// <summary>The pilot dragged, from the list or their seat, or null.</summary>
    public int? PilotId { get; private init; }

    /// <summary>A roster unit.</summary>
    public static DragSource Roster(int unitId) => new() { UnitId = unitId };

    /// <summary>A slot's unit.</summary>
    public static DragSource FromSlot(int slot) => new() { Slot = slot };

    /// <summary>A pilot.</summary>
    public static DragSource Pilot(int pilotId) => new() { PilotId = pilotId };
}

/// <summary>
///     The squad being chosen for a contract between accepting it and its mission: the contract, the slots
///     (<see cref="SquadSlots" />, as many as the contract takes within the outfit's squad limit, prefilled with the
///     remembered squad), and the roster's filter and order. It begins when a contract is accepted from the board's popup
///     or <c>merc contract accept</c> and shows as the <see cref="SquadSelectionScreen" />; Deploy accepts the contract
///     with the squad (<see cref="OutfitContracts.Deploy" />) and Cancel leaves it on the board. Actions throw
///     <see cref="InvalidOperationException" /> with a player-facing message when refused. It ends on every scene load.
/// </summary>
internal sealed class SquadSelection
{
    private static ILogger _logger = null!;

    // What each unit is worth and how it moves, which stay the same while the squad is chosen.
    private readonly Dictionary<UnitInstance, (int? Value, MovementKind Movement)> _facts = [];

    private SquadSelection(Contract contract, SquadSlots slots)
    {
        Contract = contract;
        Slots = slots;
    }

    /// <summary>The squad selection under way, or null.</summary>
    public static SquadSelection? Current { get; private set; }

    /// <summary>The contract the squad is chosen for.</summary>
    public Contract Contract { get; }

    /// <summary>The squad's slots; the first is the main unit's.</summary>
    public SquadSlots Slots { get; }

    /// <summary>The roster's movement filter.</summary>
    public RosterFilter Filter { get; private set; }

    /// <summary>The roster's order.</summary>
    public RosterSort Sort { get; private set; }

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("squad-selection", () => Current?.Describe() ?? "none");
        SceneManager.sceneLoaded += (_, _) => Current = null;
    }

    /// <summary>
    ///     Begins choosing the squad for the board's contract at <paramref name="index" /> (<see cref="OutfitContracts.Offer" />)
    ///     and shows the screen. Without a screen (it couldn't open), the selection stays under way only when
    ///     <paramref name="headless" />, for the debug channel; otherwise it is refused.
    /// </summary>
    public static SquadSelection Begin(int index, bool headless = false)
    {
        var contract = OutfitContracts.Offer(index);
        var company = ActiveOutfit.Company!;
        Current?.Cancel();
        var selection = new SquadSelection(contract,
            SquadSlots.Prefill(company, SquadSlots.CountFor(contract.MaxSquadmates, company.SquadLimit), OutfitSquad.Remembered));
        Current = selection;
        _logger.Info($"Choosing the squad for contract '{contract.Name}': {selection.Describe()}");
        if (SquadSelectionScreen.Show(selection) is { } failure)
        {
            if (headless)
                return selection;
            Current = null;
            throw new InvalidOperationException($"The squad selection can't be shown ({failure}); see the log.");
        }

        return selection;
    }

    /// <summary>The roster as filtered and ordered, each unit with why it can't deploy and the slot it is in.</summary>
    public IReadOnlyList<RosterEntry> Roster(GameItems items)
    {
        var entries = Entries(items)
            .Where(entry => Filter == RosterFilter.All || entry.Movement.ToString() == Filter.ToString())
            .ToDictionary(entry => entry.Unit);
        return RosterOrder.Sort(entries.Keys, Sort, unit => entries[unit].Threat).Select(unit => entries[unit]).ToList();
    }

    /// <summary>The roster entry of the unit <paramref name="unitId" />, whatever the filter, or null.</summary>
    public RosterEntry? Entry(int unitId, GameItems items) => Entries(items, unitId).FirstOrDefault();

    private IEnumerable<RosterEntry> Entries(GameItems items, int? only = null)
    {
        var units = ActiveOutfit.Company!.Units.Where(unit => only == null || unit.Id == only).ToList();
        if (units.Any(unit => !_facts.ContainsKey(unit)))
        {
            var movement = Movement.Load();
            var market = OutfitMarket.Current(out _) ?? OutfitMarket.Pricing();
            foreach (var unit in units)
                _facts[unit] = (market?.Value(unit), movement.Of(items.Find(unit.Chassis)));
        }

        return units.Select(unit => new RosterEntry(unit, Slots.Refusal(unit.Id), Slots.SlotOf(unit.Id), _facts[unit].Value, _facts[unit].Movement)).ToList();
    }

    /// <summary>Shows only the roster's units of <paramref name="filter" />.</summary>
    public void Show(RosterFilter filter) => Change(() => Filter = filter);

    /// <summary>Orders the roster by <paramref name="sort" />.</summary>
    public void Order(RosterSort sort) => Change(() => Sort = sort);

    /// <summary>Puts the unit <paramref name="unitId" /> into the first empty slot, as a click on its roster card does.</summary>
    public void Fill(int unitId) => Change(() => Require(Slots.Fill(unitId), unitId));

    /// <summary>Puts the unit <paramref name="unitId" /> into <paramref name="slot" />, swapping with its own slot if it is in one.</summary>
    public void Place(int unitId, int slot) => Change(() => Require(Slots.Place(unitId, slot), unitId));

    /// <summary>Swaps the units of two slots.</summary>
    public void Swap(int from, int to) => Change(() => Require(Slots.Swap(from, to), null));

    /// <summary>Empties <paramref name="slot" />, as a click on a filled slot does.</summary>
    public void Empty(int slot) => Change(() => Require(Slots.Empty(slot), null));

    /// <summary>Puts the pilot <paramref name="pilotId" /> into the first squadmate's seat without one, as a click on them does.</summary>
    public void FillSeat(int pilotId) => Change(() => Require(Slots.FillSeat(pilotId), pilotId));

    /// <summary>Puts the pilot <paramref name="pilotId" /> into the seat of <paramref name="slot" />, swapping with their own seat if they have one.</summary>
    public void Seat(int pilotId, int slot) => Change(() => Require(Slots.Seat(pilotId, slot), pilotId));

    /// <summary>Gives the seat of <paramref name="slot" /> to the base crew, as a click on its pilot does.</summary>
    public void EmptySeat(int slot) => Change(() => Require(Slots.EmptySeat(slot), null));

    /// <summary>
    ///     Fills the slots with <paramref name="unitIds" /> in order, the first as the main unit, and empties the rest;
    ///     nothing changes if a unit can't deploy, is listed twice, or there are more units than slots.
    /// </summary>
    public void Set(IReadOnlyList<int> unitIds) => Change(() =>
    {
        if (unitIds.Count > Slots.Count)
            throw new InvalidOperationException($"The squad has {Slots.Count} slot(s).");
        if (unitIds.GroupBy(id => id).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new InvalidOperationException($"Unit #{twice.Key} is listed twice.");
        foreach (var unitId in unitIds)
            if (Slots.Refusal(unitId) != DeployRefusal.None)
                Require(SlotRefusal.CantDeploy, unitId);
        for (var slot = 0; slot < Slots.Count; slot++)
            Slots.Empty(slot);
        for (var slot = 0; slot < unitIds.Count; slot++)
            Require(Slots.Place(unitIds[slot], slot), unitIds[slot]);
    });

    /// <summary>
    ///     Drops what is dragged: a roster unit is placed into <paramref name="slot" />, a slot's unit swaps with it, a pilot
    ///     takes its seat and the base crew takes it over. A drop outside any slot (null) changes nothing.
    /// </summary>
    public void Drop(DragSource source, int? slot)
    {
        if (slot is not { } target)
            return;
        if (source.UnitId is { } unitId)
            Place(unitId, target);
        else if (source.PilotId is { } pilotId)
            Seat(pilotId, target);
        else if (source == DragSource.BaseCrew)
            EmptySeat(target);
        else if (source.Slot is { } from && from != target)
            Swap(from, target);
    }

    /// <summary>Accepts the contract with the squad in the slots and loads its mission; the selection ends.</summary>
    public void Deploy()
    {
        if (Current != this)
            throw new InvalidOperationException("The squad selection is closed.");
        OutfitContracts.Deploy(Contract.Id, Slots);
        End();
    }

    /// <summary>Ends the selection without accepting the contract, which stays on the board.</summary>
    public void Cancel()
    {
        if (Current != this)
            return;
        _logger.Info($"Cancelled the squad selection for contract '{Contract.Name}'");
        End();
    }

    /// <summary>Why <paramref name="unit" /> can't deploy, for the player: "In work until Day 6 (month 1)" or "Wreck".</summary>
    public static string Reason(Company company, UnitInstance unit) => MercText.State(company.StateOf(unit));

    /// <summary>The slots and the roster as text, for the log and the debug channel.</summary>
    public string Describe()
    {
        var company = ActiveOutfit.Company;
        string Unit(int? id) => id is not { } unitId ? "empty" : company?.Units.FirstOrDefault(u => u.Id == unitId)?.ToString() ?? $"#{unitId}";
        string Pilot(int slot) => Slots.PilotAt(slot) is { } pilot ? $" with {pilot}" : "";
        return $"contract '{Contract.Name}', slots [{string.Join(", ", Slots.Units.Select((id, i) => $"{i + 1}: {Unit(id)}{Pilot(i)}"))}], " +
               $"filter {Filter}, sort {Sort}";
    }

    private void End()
    {
        if (Current == this)
            Current = null;
    }

    private void Change(Action change)
    {
        if (Current != this)
            throw new InvalidOperationException("The squad selection is closed.");
        change();
    }

    private void Require(SeatRefusal refusal, int? pilotId)
    {
        if (refusal == SeatRefusal.None)
            return;
        var name = pilotId is { } id ? ActiveOutfit.Company!.Pilots.Find(id)?.Callsign ?? $"#{id}" : "The base crew";
        throw new InvalidOperationException(refusal switch
        {
            SeatRefusal.NoSuchPilot => $"The outfit has no pilot {name}.",
            SeatRefusal.MainUnit => "You fly the main unit.",
            SeatRefusal.NoUnit => "No unit in that slot.",
            SeatRefusal.AlreadySeated => $"{name} is already Squadmate {Slots.SeatOf(pilotId!.Value)}.",
            SeatRefusal.NoFreeSeat => "No free seat.",
            _ => $"The squad has {Slots.Count} slot(s)."
        });
    }

    private void Require(SlotRefusal refusal, int? unitId)
    {
        if (refusal == SlotRefusal.None)
            return;
        var company = ActiveOutfit.Company!;
        var unit = unitId is { } id ? company.Units.FirstOrDefault(u => u.Id == id) : null;
        var name = unit?.ToString() ?? $"#{unitId}";
        throw refusal switch
        {
            SlotRefusal.CantDeploy when unit != null => new InvalidOperationException($"{name} can't deploy: {OutfitSquad.Describe(Slots.Refusal(unit.Id))}."),
            SlotRefusal.CantDeploy => new InvalidOperationException($"The outfit has no unit {name}."),
            SlotRefusal.AlreadyInSquad => new InvalidOperationException($"{name} is already in slot {Slots.SlotOf(unitId!.Value) + 1}."),
            SlotRefusal.SquadFull => new InvalidOperationException("Every slot is filled."),
            _ => new InvalidOperationException($"The squad has {Slots.Count} slot(s).")
        };
    }
}
