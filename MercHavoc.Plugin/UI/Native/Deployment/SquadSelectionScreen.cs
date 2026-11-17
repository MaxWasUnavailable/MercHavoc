using System;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.Hub;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.Deployment;

/// <summary>
///     The squad selection screen, a <see cref="ModalScreen" /> over the main game menu that shows the
///     <see cref="SquadSelection" /> under way. Under the contract's name: the roster's movement filters (All, Mech,
///     Wheeled, Tracked, Hover) and orders (Number, Name, Condition, Threat), the roster as unit tiles
///     (<see cref="NativeWidgets.UnitTile" />), and at the bottom the slots, the first for the main unit, with Deploy and
///     Cancel. A roster unit that can't deploy is faded and can't be chosen, its reason on the tile (the cogwheel and the
///     days left, or "Wreck") and on its card; one already in a slot is tinted and framed. Clicking a roster unit fills
///     the first empty slot, clicking a filled slot empties it; a roster unit dragged onto a slot goes there (swapping with
///     its own slot if it is in one), a slot dragged onto another swaps them (<see cref="UnitDrag" />). Hovering a unit
///     shows its <see cref="UnitCard" />. Cancel, Escape and Back close it and leave the contract on the board.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnEscape))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnBackAction))]
internal sealed class SquadSelectionScreen : ModalScreen
{
    internal const string FeatureName = "Squad selection";
    private const float Spacing = 8f;
    private const float ActionWidth = 320f;
    private static readonly Vector2 WindowMin = new(0.04f, 0.04f);
    private static readonly Vector2 WindowMax = new(0.96f, 0.9f);

    private static ILogger _logger = null!;
    private static SquadSelectionScreen? _open;

    private SquadSelection _selection = null!;
    private GameItems? _items;
    private RectTransform? _card;
    private RectTransform? _cardAnchor;

    /// <summary>The open screen, or null.</summary>
    public static SquadSelectionScreen? Current => _open == null ? null : _open;

    /// <summary>The unit whose card shows, or null.</summary>
    public int? CardUnit { get; private set; }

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
            _open = Open<SquadSelectionScreen>("MercHavoc.SquadSelection", WindowMin, WindowMax, _logger, screen =>
            {
                screen._selection = selection;
                selection.Changed += screen.Rebuild;
            });
            return null;
        }
        catch (Exception e)
        {
            _logger.Error("The squad selection screen failed to open", e);
            return e.Message;
        }
    }

    /// <summary>Shows the card of the unit <paramref name="unitId" /> beside <paramref name="anchor" />, replacing any other.</summary>
    public void ShowCard(int unitId, RectTransform anchor)
    {
        HideCard();
        var company = GameMode.ActiveOutfit.Company;
        if (company == null || _selection.Entry(unitId, Items) is not { } entry)
            return;
        try
        {
            _card = UnitCard.Show((RectTransform)transform, anchor, company, entry, Items);
            _cardAnchor = anchor;
            CardUnit = unitId;
        }
        catch (Exception e)
        {
            _logger.Error($"Could not show the card of unit #{unitId}", e);
            HideCard();
        }
    }

    /// <summary>Hides the card shown for <paramref name="anchor" />, or any card without one.</summary>
    public void HideCard(RectTransform? anchor = null)
    {
        if (anchor != null && anchor != _cardAnchor)
            return;
        if (_card != null)
            Destroy(_card.gameObject);
        _card = null;
        _cardAnchor = null;
        CardUnit = null;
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
        ShowCard(unitId, (RectTransform)cards[0].transform);
        return CardUnit == unitId;
    }

    /// <summary>Drops a drag on <paramref name="slot" /> (null outside any slot) through <see cref="SquadSelection.Drop" />.</summary>
    public void Drop(DragSource source, int? slot) => Run(() => _selection.Drop(source, slot));

    protected override void Build(PageContext context)
    {
        HideCard();
        _items ??= GameItems.Load();
        var company = context.Company;
        var slots = _selection.Slots;
        var contract = _selection.Contract;
        var column = NativeWidgets.Column(context.Root, Spacing);

        NativeWidgets.Header(column, $"Squad for {contract.Name}");
        NativeWidgets.Label(column, "Click a unit to add it, drag it onto a slot to place it, click a slot to empty it.", NativeWidgets.MutedColor)
            .fontStyle |= TMPro.FontStyles.Italic;

        var controls = NativeWidgets.Row(column, Spacing);
        foreach (var filter in (RosterFilter[])Enum.GetValues(typeof(RosterFilter)))
            NativeWidgets.FilterButton(controls, filter.ToString(), () => context.Run(() =>
            {
                _selection.Show(filter);
                context.ScrollToTop();
            }), filter == _selection.Filter);
        NativeWidgets.Label(controls, "Sort by").alignment = TMPro.TextAlignmentOptions.MidlineRight;
        foreach (var sort in (RosterSort[])Enum.GetValues(typeof(RosterSort)))
            NativeWidgets.FilterButton(controls, sort.ToString(), () => context.Run(() => _selection.Order(sort)), sort == _selection.Sort);

        var roster = _selection.Roster(Items);
        var list = NativeWidgets.ScrollList(column);
        if (roster.Count == 0)
            NativeWidgets.Label(list, company.Units.Count == 0 ? "The outfit has no units." : "No unit of this kind.");
        else
        {
            NativeWidgets.LayOut(context.Root);
            var grid = NativeWidgets.TileGrid(list, HubRows.TileColumns(context.Root, 1f, 0f));
            foreach (var entry in roster)
                RosterTile(grid, context, entry);
        }

        NativeWidgets.SubHeader(column, "Squad");
        var slotRow = NativeWidgets.Row(column, Spacing, false);
        for (var slot = 0; slot < slots.Count; slot++)
            SlotTile(slotRow, context, slot);

        var actions = NativeWidgets.Row(column, Spacing, false);
        NativeWidgets.Layout(NativeWidgets.Button(actions, slots.CanDeploy ? $"Deploy {slots.Units.Count(u => u != null)} unit(s)" : "Deploy",
            () => context.Run(_selection.Deploy), slots.CanDeploy)).preferredWidth = ActionWidth;
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Cancel", () => context.Run(_selection.Cancel))).preferredWidth = ActionWidth;
        if (!slots.CanDeploy)
            NativeWidgets.Label(column, "Choose the main unit for the first slot to deploy.", NativeWidgets.MutedColor);
    }

    protected override void BuildFallback(RectTransform root)
    {
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, "The squad selection failed to build; see the log. Cancel leaves the contract on the board.", NativeWidgets.RefusalColor);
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

        if (_card != null && _cardAnchor == null)
            HideCard();
        else if (_card != null)
            UnitCard.Place(_card, (RectTransform)transform, _cardAnchor!);
        base.LateUpdate();
    }

    protected override void OnClosed()
    {
        HideCard();
        _selection.Changed -= Rebuild;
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

    private void RosterTile(Transform grid, PageContext context, RosterEntry entry)
    {
        var company = context.Company;
        var unit = entry.Unit;
        var tile = NativeWidgets.UnitTile(grid, company, unit, Items, () => context.Run(() => _selection.Fill(unit.Id)));
        if (entry.Refusal != DeployRefusal.None)
        {
            if (entry.Refusal == DeployRefusal.Wrecked)
                tile.Note("Wreck");
            tile.Dimmed();
        }
        else if (entry.Slot is { } slot)
        {
            tile.Selected(true).Frame().Badge(slot == 0 ? "Main" : $"Squadmate {slot}");
        }

        UnitDrag.Attach(tile.GameObject, this, unit.Id, null, entry.Refusal == DeployRefusal.None ? DragSource.Roster(unit.Id) : null);
    }

    private void SlotTile(Transform row, PageContext context, int slot)
    {
        var company = context.Company;
        var cell = NativeWidgets.Column(row, 2f, false);
        var size = NativeTemplates.Current!.TileGrid.cellSize;
        var layout = NativeWidgets.Layout(cell);
        layout.preferredWidth = size.x;
        layout.flexibleWidth = 0f;
        NativeWidgets.Label(cell, slot == 0 ? "Main unit" : $"Squadmate {slot}", slot == 0 ? NativeWidgets.SelectedColor : NativeWidgets.MutedColor);
        var holder = NativeWidgets.TileGrid(cell, 1);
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
            tile = NativeWidgets.UnitTile(holder, company, unit, Items, () => context.Run(() => _selection.Empty(slot)));
        var cellLayout = NativeWidgets.Layout(holder);
        cellLayout.preferredHeight = size.y;
        cellLayout.preferredWidth = size.x;
        UnitDrag.Attach(tile.GameObject, this, unit?.Id, slot, unit == null ? null : DragSource.FromSlot(slot));
    }
}
