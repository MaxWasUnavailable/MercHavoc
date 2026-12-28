using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.Deployment;

/// <summary>
///     The squad selection screen, a <see cref="ModalScreen" /> over the main game menu that shows the
///     <see cref="SquadSelection" /> under way. Under the contract's name, difficulty, type and target: the roster's movement filters (All, Walker,
///     Wheeled, Tracked, Hover) and orders (Number, Name, Condition, Threat), the roster as unit tiles
///     (<see cref="NativeWidgets.UnitTile" />) with the pilots and the base crew beside it (<see cref="PilotRow" />), and at
///     the bottom the slots, the first for the main unit, each a unit and its seat (<see cref="SeatCard" />), with Deploy
///     and Cancel. A roster unit that can't deploy is faded and can't be chosen, its reason on the tile (the cogwheel and the
///     days left, or "Wreck") and on its card; one already in a slot is tinted and framed. Clicking a roster unit fills
///     the first empty slot, clicking a filled slot empties it; a roster unit dragged onto a slot goes there (swapping with
///     its own slot if it is in one), a slot dragged onto another swaps them (<see cref="UnitDrag" />). Hovering a unit
///     shows its <see cref="HoverCard" /> (<see cref="StatCards.OfUnit" />, with why it can't deploy and its threat).
///     Pilots work the same way: a click on one puts them in the first free seat, a click on their seat takes them out,
///     and one dragged onto a slot sits there, swapping with who has the seat if they come from another; the base crew
///     dragged onto a slot takes its pilot out. Without pilot content there are neither pilots nor seats.
///     Each of these changes only the tiles, slots and buttons that show it: a unit's tile is made when the roster first
///     lists it and kept. Cancel, Escape and Back close it and leave the contract on the board.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnEscape))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnBackAction))]
internal sealed class SquadSelectionScreen : ModalScreen
{
    internal const string FeatureName = "Squad selection";
    private const float Spacing = 8f;
    private const float PaneSpacing = 24f;
    private const float RosterShare = 5f;
    private const float PilotsShare = 3f;
    private const float PilotSpacing = 10f;
    private const float SlotSpacing = 32f;
    private const float ActionWidth = 320f;
    private const float FactsInset = 8f;
    private static readonly Vector2 WindowMin = new(0.04f, 0.04f);
    private static readonly Vector2 WindowMax = new(0.96f, 0.9f);

    private static ILogger _logger = null!;
    private static SquadSelectionScreen? _open;

    private SquadSelection _selection = null!;
    private GameItems? _items;

    // The parts of the page that show the selection, of the page's last build.
    private readonly Dictionary<int, NativeTile> _roster = [];
    private readonly List<SlotView> _slots = [];
    private readonly List<(Pilot Pilot, PilotRow Row)> _pilots = [];
    private PilotRow? _baseCrew;
    private RectTransform _grid = null!;
    private TMP_Text _none = null!;
    private Button _deploy = null!;
    private TMP_Text _noMainUnit = null!;

    /// <summary>The open screen, or null.</summary>
    public static SquadSelectionScreen? Current => _open == null ? null : _open;

    /// <summary>The unit whose card shows, or null.</summary>
    public int? CardUnit =>
        HoverCard.Shown is { } shown && shown.transform.IsChildOf(transform) && shown.GetComponent<UnitDrag>() is { } card ? card.UnitId : null;

    internal static void Initialize(ILogger logger) => _logger = logger;

    /// <summary>Shows the screen for <paramref name="selection" />; returns why it couldn't, or null.</summary>
    internal static string? Show(SquadSelection selection)
    {
        if (!Features.IsEnabled(typeof(SquadSelectionScreen)))
            return $"feature '{FeatureName}' is disabled";
        try
        {
            if (_open != null)
                _open.Close();
            _open = Open<SquadSelectionScreen>("MercHavoc.SquadSelection", WindowMin, WindowMax, _logger, screen => screen._selection = selection);
            return null;
        }
        catch (Exception e)
        {
            _logger.Error("The squad selection screen failed to open", e);
            return e.Message;
        }
    }

    /// <summary>
    ///     Shows the card of the unit <paramref name="unitId" /> as hovering its roster card would, or its slot's card when
    ///     the roster's filter hides it; false when neither is shown.
    /// </summary>
    public bool Hover(int unitId)
    {
        var cards = GetComponentsInChildren<UnitDrag>().Where(c => c.UnitId == unitId).OrderBy(c => c.Slot != null).ToList();
        if (cards.Count == 0)
            return false;
        return cards[0].GetComponent<HoverCard>() is { } card && card.Show();
    }

    /// <summary>Drops a drag on <paramref name="slot" /> (null outside any slot) through <see cref="SquadSelection.Drop" />.</summary>
    public void Drop(DragSource source, int? slot) => Change(() => _selection.Drop(source, slot), ShowSquad);

    /// <summary>Rebuilds the page, for a selection changed outside it.</summary>
    public void Refresh() => Rebuild();

    protected override void Build(PageContext context)
    {
        _items ??= GameItems.Load();
        var company = context.Company;
        var contract = _selection.Contract;
        var column = NativeWidgets.Column(context.Root, Spacing);

        var header = NativeWidgets.Header(column, $"Squad for {contract.Name}");
        Facts(header, contract);

        var controls = NativeWidgets.Row(column, Spacing);
        controls.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        SelectionMarks<RosterFilter> filters = null!;
        SelectionMarks<RosterSort> sorts = null!;
        RectTransform list = null!;
        filters = NativeWidgets.FilterButtons(controls, _selection.Filter, filter => context.Change(() => _selection.Show(filter), () =>
        {
            filters.Select(filter);
            ShowRoster(company);
            list.anchoredPosition = Vector2.zero;
        }));
        NativeWidgets.Label(controls, "Sort By").alignment = TextAlignmentOptions.MidlineRight;
        sorts = NativeWidgets.FilterButtons(controls, _selection.Sort, sort => context.Change(() => _selection.Order(sort), () =>
        {
            sorts.Select(sort);
            ShowRoster(company);
        }));

        var book = PilotContent.Book;
        var panes = NativeWidgets.Row(column, PaneSpacing);
        NativeWidgets.Layout(panes).flexibleHeight = 1f;
        list = NativeWidgets.ScrollList(HubRows.Pane(panes, RosterShare, true));
        _none = NativeWidgets.Label(list, company.Units.Count == 0 ? "No units" : "None");
        if (book != null)
            BuildPilots(HubRows.Pane(panes, PilotsShare, true), company, book);
        NativeWidgets.LayOut(context.Root);
        var tileColumns = book == null
            ? HubRows.TileColumns(context.Root, 1f, 0f)
            : HubRows.TileColumns(context.Root, RosterShare / (RosterShare + PilotsShare), PaneSpacing);
        _grid = NativeWidgets.TileGrid(list, tileColumns);
        _roster.Clear();

        NativeWidgets.SubHeader(column, "Squad");
        var slotRow = NativeWidgets.Row(column, SlotSpacing, false);
        _slots.Clear();
        for (var slot = 0; slot < _selection.Slots.Count; slot++)
        {
            _slots.Add(Slot(slotRow, slot, book != null));
            FillSlot(slot, company);
            FillSeat(slot, company);
        }

        var actions = NativeWidgets.Row(column, Spacing, false);
        _deploy = NativeWidgets.Button(actions, "Deploy", () => context.Run(_selection.Deploy));
        NativeWidgets.Layout(_deploy).preferredWidth = ActionWidth;
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Cancel", () => context.Run(_selection.Cancel))).preferredWidth = ActionWidth;
        _noMainUnit = NativeWidgets.Label(column, "No main unit", NativeWidgets.MutedColor);
        ShowRoster(company);
        ShowPilots();
        ShowDeployable();
    }

    // Shows the slots as they are now, and the marks of the roster's units in them.
    private void ShowSquad()
    {
        var company = ActiveOutfit.Company!;
        ShowRoster(company);
        ShowPilots();
        for (var slot = 0; slot < _slots.Count; slot++)
        {
            var view = _slots[slot];
            var unit = _selection.Slots.Units[slot];
            var seatChanged = view.Pilot != _selection.Slots.PilotAt(slot)?.Id || view.Unit == null != (unit == null);
            if (view.Unit != unit)
                Refill(view.Tile, () => FillSlot(slot, company));
            if (seatChanged)
                Refill(view.Seat, () => FillSeat(slot, company));
        }

        ShowDeployable();
    }

    // The pilots in the order they joined and the base crew after them, under the names of the skills.
    private void BuildPilots(RectTransform pane, Company company, PilotBook book)
    {
        _pilots.Clear();
        NativeWidgets.SubHeader(pane, "Pilots");
        var columns = NativeWidgets.Column(pane);
        var list = NativeWidgets.ScrollList(pane, PilotSpacing);
        PilotRow.Header(columns, list, false);
        foreach (var pilot in company.Pilots.Pilots)
            _pilots.Add((pilot, Row(Crew.Of(pilot, book.Rules), DragSource.Pilot(pilot.Id), () => Change(() => _selection.FillSeat(pilot.Id), ShowSquad))));
        _baseCrew = Row(Crew.Of(null, book.Rules), DragSource.BaseCrew, () => { });
        _baseCrew.Button.interactable = false;

        PilotRow Row(Crew crew, DragSource source, Action onClick)
        {
            var row = PilotRow.Create(list, book.Faces, crew.Pilot?.Profile.Face, crew.Skills, crew.Pilot is { Nickname: null } pilot ? pilot.Name : crew.Name,
                new StatusLine(""), null, onClick);
            UnitDrag.Attach(row.Button.gameObject, this, null, null, source);
            return row;
        }
    }

    // Marks the pilots and the base crew who fly, each with their squadmates.
    private void ShowPilots()
    {
        foreach (var (pilot, row) in _pilots)
            ShowSeats(row, _selection.Slots.SeatOf(pilot.Id) is { } slot ? [slot] : []);
        if (_baseCrew != null)
            ShowSeats(_baseCrew, Enumerable.Range(1, _selection.Slots.Count - 1)
                .Where(slot => _selection.Slots.Units[slot] != null && _selection.Slots.PilotAt(slot) == null).ToList());
    }

    private static void ShowSeats(PilotRow row, IReadOnlyList<int> slots)
    {
        row.Mark(slots.Count > 0);
        row.Say(slots.Count == 0 ? new StatusLine("Ready", StatusTone.Good)
            : new StatusLine($"{(slots.Count == 1 ? "Squadmate" : "Squadmates")} {string.Join(", ", slots)}", StatusTone.Warning));
    }

    private void ShowDeployable()
    {
        _deploy.interactable = _selection.Slots.CanDeploy;
        // Its line keeps its height, so the slots stay where they are.
        _noMainUnit.alpha = _selection.Slots.CanDeploy ? 0f : 1f;
    }

    // The contract's difficulty, type and target at the right of the header.
    private static void Facts(TMP_Text header, Contract contract)
    {
        var facts = Instantiate(header, header.transform.parent);
        facts.name = "MercHavoc.Facts";
        facts.horizontalAlignment = HorizontalAlignmentOptions.Right;
        facts.margin = new Vector4(0f, 0f, FactsInset, 0f);
        facts.text = string.Join("  |  ", new[]
        {
            Difficulties.Label(contract.Difficulty), contract.Type == null ? null : ContractTemplate.TypeName(contract.Type), $"Target: {contract.TargetName}"
        }.Where(fact => fact != null));
    }

    // Shows the roster as filtered and ordered, each unit with its slot.
    private void ShowRoster(Company company)
    {
        var entries = _selection.Roster(Items);
        foreach (var id in _roster.Keys.Except(entries.Select(entry => entry.Unit.Id)))
            _roster[id].GameObject.SetActive(false);
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (!_roster.TryGetValue(entry.Unit.Id, out var tile))
                _roster[entry.Unit.Id] = tile = RosterTile(_grid, company, entry);
            tile.GameObject.SetActive(true);
            if (tile.GameObject.transform.GetSiblingIndex() != i)
                tile.GameObject.transform.SetSiblingIndex(i);
            if (entry.Refusal != DeployRefusal.None)
                continue;
            tile.Selected(entry.Slot != null).Framed(entry.Slot != null);
            if (entry.Slot is { } slot)
                tile.Badge(SlotName(slot));
            else
                NativeWidgets.ConditionBadge(tile, entry.Unit);
        }

        _grid.gameObject.SetActive(entries.Count > 0);
        _none.gameObject.SetActive(entries.Count == 0);
    }

    protected override void BuildFallback(RectTransform root)
    {
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, "Squad selection failed to build; see the log.", NativeWidgets.RefusalColor);
        NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(column, expandWidth: false), "Cancel", () => Run(_selection.Cancel)))
            .preferredWidth = ActionWidth;
    }

    protected override void LateUpdate()
    {
        if (SquadSelection.Current != _selection)
        {
            Close();
            return;
        }

        base.LateUpdate();
    }

    protected override void OnClosed()
    {
        if (_open == this)
            _open = null;
    }

    private void OnEnable()
    {
        PlayerInputController.OnEscape += OnEscape;
        PlayerInputController.OnBackAction += OnEscape;
    }

    private void OnDisable()
    {
        PlayerInputController.OnEscape -= OnEscape;
        PlayerInputController.OnBackAction -= OnEscape;
    }

    private void OnEscape()
    {
        if (SquadSelection.Current == _selection)
            Run(_selection.Cancel);
    }

    private GameItems Items => _items ??= GameItems.Load();

    private NativeTile RosterTile(Transform grid, Company company, RosterEntry entry)
    {
        var unit = entry.Unit;
        var tile = NativeWidgets.UnitTile(grid, company, unit, Items, () => Change(() => _selection.Fill(unit.Id), ShowSquad));
        if (entry.Refusal != DeployRefusal.None)
        {
            if (entry.Refusal == DeployRefusal.Wrecked)
                tile.Note("Wreck");
            tile.Dimmed();
        }

        UnitDrag.Attach(tile.GameObject, this, unit.Id, null, entry.Refusal == DeployRefusal.None ? DragSource.Roster(unit.Id) : null);
        Card(tile, company, entry);
        return tile;
    }

    private static string SlotName(int slot) => slot == 0 ? "Main Unit" : $"Squadmate {slot}";

    // A slot's name over the holders of its unit's tile and, with seats, of its seat.
    private static SlotView Slot(Transform row, int slot, bool seats)
    {
        var cell = NativeWidgets.Column(row, 2f, false);
        NativeWidgets.Layout(cell).flexibleWidth = 0f;
        NativeWidgets.Label(cell, SlotName(slot), slot == 0 ? NativeWidgets.SelectedColor : NativeWidgets.MutedColor);
        var cards = NativeWidgets.Row(cell, Spacing, false);
        var tile = CardHolder(cards);
        if (!seats)
            return new SlotView(tile, null);
        var seat = CardHolder(cards);
        SeatCard.Fit(seat.GetComponent<GridLayoutGroup>());
        return new SlotView(tile, seat);
    }

    // Holds a card in a tile's size.
    private static RectTransform CardHolder(Transform row)
    {
        var size = NativeTemplates.Current!.TileGrid.cellSize;
        var holder = NativeWidgets.TileGrid(row, 1);
        var cellLayout = NativeWidgets.Layout(holder);
        cellLayout.minHeight = cellLayout.preferredHeight = size.y;
        cellLayout.minWidth = cellLayout.preferredWidth = size.x;
        return holder;
    }

    // Replaces the card in a holder, whose focus goes to the new one.
    private static void Refill(RectTransform? holder, Func<Button?> fill)
    {
        if (holder == null)
            return;
        var events = EventSystem.current;
        var focused = events != null && events.currentSelectedGameObject is var control && control != null && control.transform.IsChildOf(holder);
        NativeWidgets.Discard(holder);
        var card = fill();
        if (focused && card != null)
            events!.SetSelectedGameObject(card.gameObject);
    }

    private Button FillSlot(int slot, Company company)
    {
        var view = _slots[slot];
        var holder = view.Tile;
        var unitId = _selection.Slots.Units[slot];
        var unit = unitId is { } id ? company.Units.FirstOrDefault(u => u.Id == id) : null;
        NativeTile tile;
        if (unit == null)
        {
            tile = NativeWidgets.Tile(holder, null, "Empty", () => { });
            if (tile.Preview != null)
                tile.Preview.enabled = false;
        }
        else
            tile = NativeWidgets.UnitTile(holder, company, unit, Items, () => Change(() => _selection.Empty(slot), ShowSquad));
        view.Unit = unitId;
        UnitDrag.Attach(tile.GameObject, this, unit?.Id, slot, unit == null ? null : DragSource.FromSlot(slot));
        if (unit != null && _selection.Entry(unit.Id, Items) is { } entry)
            Card(tile, company, entry);
        return tile.Button;
    }

    // The seat beside a squadmate's unit; a slot without a unit has none.
    private Button? FillSeat(int slot, Company company)
    {
        var view = _slots[slot];
        var pilot = _selection.Slots.PilotAt(slot);
        view.Pilot = pilot?.Id;
        if (view.Seat == null || PilotContent.Book is not { } book)
            return null;
        if (slot == 0)
        {
            SeatCard.You(view.Seat);
            return null;
        }

        if (_selection.Slots.Units[slot] == null)
            return null;
        var seat = SeatCard.Create(view.Seat, book.Faces, Crew.Of(pilot, book.Rules), () => Change(() => _selection.EmptySeat(slot), ShowSquad));
        UnitDrag.Attach(seat.gameObject, this, null, slot, pilot == null ? null : DragSource.Pilot(pilot.Id));
        return seat;
    }

    // The holders of a slot's cards and what they show.
    private sealed class SlotView(RectTransform tile, RectTransform? seat)
    {
        public RectTransform Tile { get; } = tile;
        public RectTransform? Seat { get; } = seat;
        public int? Unit { get; set; }
        public int? Pilot { get; set; }
    }

    private void Card(NativeTile tile, Company company, RosterEntry entry)
    {
        var refused = entry.Refusal != DeployRefusal.None;
        var threat = entry.Threat is { } t ? $"{t} ({MercText.Scrip(entry.Value!.Value)})" : null;
        StatCards.OfUnit(tile, company, entry.Unit, Items, refused, threat);
    }
}
