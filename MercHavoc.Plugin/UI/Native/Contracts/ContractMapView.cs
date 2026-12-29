using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Worlds;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The strategic map's sectors with the contract board on them: the fills under the outlines (<see cref="SectorFills" />),
///     a label a sector (<see cref="SectorLabel" />), the key (<see cref="SectorKey" />), a pin for each offer
///     (<see cref="OfferPin" />) and the offers at the right (<see cref="OfferList" />). A click on a pin or a row selects its
///     offer: its row opens, the other pins dim, the way there shows with its days, and the crosshair, which rests where the
///     outfit stands, moves to it; another click on it takes that back. All but the fills is on an object
///     in the place of the game's region notes, which it hides, covering the crosshair's rect
///     (<see cref="SelectedLocationLineRenderers" />), whose bottom-left corner is the origin of map locations. Brought up to
///     date each time the map is shown; selecting changes only what looks different.
/// </summary>
[Feature(ContractBoardMap.FeatureName)]
internal sealed class ContractMapView : MonoBehaviour
{
    private const float DayMarkHeight = 25.5f;
    private const float DayMarkFont = 16f;
    private const float DayMarkPadding = 7.5f;

    // What the boxes on the map keep from its edges and the list.
    private const double EdgeMargin = 10;

    private static readonly Color DayMarkFill = new(0.067f, 0.059f, 0.055f);
    private static readonly Vector3[] Corners = new Vector3[4];

    private readonly List<OfferPin> _pins = [];
    private readonly Dictionary<string, SectorLabel> _labels = new();
    private LocationNote _template = null!;
    private UiEscapeMenuManager? _escapeMenu;
    private RectTransform _pinLayer = null!;
    private RectTransform _dayLayer = null!;
    private WayLine _way = null!;
    private OfferList? _list;
    private GameObject? _key;
    private SectorFills? _fills;
    private bool _dirty;

    /// <summary>The map's crosshair, whose rect the view covers.</summary>
    public SelectedLocationLineRenderers Crosshair { get; private set; } = null!;

    /// <summary>The pins shown, in board order.</summary>
    public IReadOnlyList<OfferPin> Pins => _pins;

    /// <summary>The offers listed, as sorted.</summary>
    public IEnumerable<BoardOffer> Offers => _list?.Rows.Select(r => r.Offer) ?? [];

    /// <summary>The id of the contract selected, or null.</summary>
    public string? SelectedId { get; private set; }

    /// <summary>Whether the map's pins and list take input; off while the contract window covers them, so navigation keys stay in it.</summary>
    public bool Interactable
    {
        set
        {
            var map = transform.parent.gameObject;
            var group = map.GetComponent<CanvasGroup>();
            if (group == null)
                group = map.AddComponent<CanvasGroup>();
            group.interactable = value;
        }
    }

    /// <summary>
    ///     Adds the view in the place of the region notes, whose container it switches off, and shows it. Its boxes are copies of
    ///     <paramref name="note" />.
    /// </summary>
    public static ContractMapView Create(LocationNote note, SelectedLocationLineRenderers crosshair)
    {
        var notes = note.transform.parent;
        var gameObject = new GameObject("MercHavoc.ContractMap", typeof(RectTransform));
        gameObject.SetActive(false);
        gameObject.transform.SetParent(notes.parent, false);
        gameObject.transform.SetSiblingIndex(notes.GetSiblingIndex() + 1);
        notes.gameObject.SetActive(false);
        var view = gameObject.AddComponent<ContractMapView>();
        view._template = note;
        view.Crosshair = crosshair;
        view._escapeMenu = FindAnyObjectByType<UiEscapeMenuManager>(FindObjectsInactive.Include);
        gameObject.SetActive(true);
        return view;
    }

    /// <summary>Selects the offer with the id <paramref name="contractId" /> and shows its row, or for null none.</summary>
    public void Select(string? contractId)
    {
        if (_list == null)
            return;

        foreach (var row in _list.Rows.Where(r => r.Details != null))
            row.Close();
        _list.Notice = "";
        var opened = _list.Rows.FirstOrDefault(r => r.Offer.Contract.Id == contractId);
        SelectedId = opened?.Offer.Contract.Id;
        if (opened != null)
        {
            var contract = opened.Offer.Contract;
            var state = OutfitWorld.World.SectorOf(contract.Map, contract.Layout) is { } sector ? OutfitWorld.States[sector.Id] : null;
            opened.Open(ActiveOutfit.Company!.Date, state, OutfitWar.WinOf(contract), () => ContractBoardMap.ShowDetails(contract.Id));
        }

        _list.Link();
        if (opened != null)
            _list.Reveal(opened);
        foreach (var pin in _pins)
            pin.Show(SelectedId);
        ShowWay(_pins.FirstOrDefault(p => p.Contract.Id == SelectedId));
    }

    /// <summary>Gives the focus to the list.</summary>
    public void Focus() => _list?.Focus();

    /// <summary>Shows <paramref name="message" /> under the list until an offer is selected or the map is shown again; false without a list.</summary>
    public bool ShowNotice(string message)
    {
        if (_list == null || _dirty)
            return false;
        _list.Notice = message;
        return true;
    }

    private void Toggle(string contractId) => Select(contractId == SelectedId ? null : contractId);

    private void OnEnable() => _dirty = true;

    private void Update()
    {
        if (_list != null && !_dirty && !ContractBoardMap.WindowOpen && !MenuTabs.Blocked && (_escapeMenu == null || !_escapeMenu.PanelOpen))
            NavigationKeys.Drive(_list.Root, _list.Focus);
        _list?.Follow();
    }

    private void LateUpdate()
    {
        if (!_dirty)
            return;

        _dirty = false;
        try
        {
            Rebuild();
        }
        catch (Exception e)
        {
            ContractBoardMap.Logger.Error("Failed to show the contract board on the strategic map", e);
        }
    }

    private void Rebuild()
    {
        AlignWithOrigin();
        if (ContractRules.World is not { } world)
            return;

        if (_list == null)
            Lay(world);
        var states = OutfitWorld.States;
        _fills?.Show(states);
        foreach (var sector in world.Sectors)
            _labels[sector.Id].Show(states[sector.Id]);
        if (_key != null)
            Destroy(_key);
        _key = SectorKey.Create(transform, world, states);

        IReadOnlyList<Contract> board = [];
        string? refusal = null;
        try
        {
            board = OutfitContracts.Board();
        }
        catch (InvalidOperationException e)
        {
            refusal = e.Message;
            ContractBoardMap.Logger.Warn($"The strategic map shows no contracts: {e.Message}");
        }

        ShowPins(world, board);
        _list!.Fill(board.Select(c => new BoardOffer(c, OutfitWorld.DaysTo(c.Map, c.Layout) ?? 0)).ToList(), Toggle);
        Select(SelectedId);
        _list.Notice = refusal ?? Notices.Take() ?? "";
    }

    // What stays for as long as the menu is open, from the lowest to the highest.
    private void Lay(World world)
    {
        _fills = Fill(world);
        _way = WayLine.Create(transform);
        _pinLayer = Layer("MercHavoc.Pins");
        var labels = Layer("MercHavoc.Labels");
        foreach (var sector in world.Sectors)
            _labels[sector.Id] = new SectorLabel(_template, labels, sector);
        _dayLayer = Layer("MercHavoc.Days");
        _list = new OfferList((RectTransform)transform);
    }

    private void ShowPins(World world, IReadOnlyList<Contract> board)
    {
        _pins.Clear();
        NativeWidgets.Discard(_pinLayer);
        foreach (var contract in board)
        {
            if (world.PlaceOf(contract.Map, contract.Layout) is { } place)
                _pins.Add(new OfferPin(_template, _pinLayer, contract, place.At, () => Toggle(contract.Id)));
        }

        var boxes = ContractMap.Pins(_pins.Select(p => p.At).ToList(), _pins.Select(p => (double)p.Width).ToList(), OfferPin.Height, LabelAreas(), Bounds());
        for (var i = 0; i < _pins.Count; i++)
            _pins[i].Place(boxes[i]);
    }

    // The way to a pin's place with a mark where each day ends, and the crosshair there; without one, the crosshair where
    // the outfit stands.
    private void ShowWay(OfferPin? pin)
    {
        NativeWidgets.Discard(_dayLayer);
        var world = OutfitWorld.World;
        var from = OutfitWorld.Sector;
        var target = pin?.At ?? from.Stand;
        Crosshair.UpdateLineLocation((float)target.X, (float)target.Y);
        if (pin == null || world.SectorOf(pin.Contract.Map, pin.Contract.Layout) is not { } to)
        {
            _way.Show([]);
            return;
        }

        var way = world.Way(from, to, pin.At);
        _way.Show(way.Points);
        var taken = LabelAreas().Append(pin.Box).ToList();
        for (var i = 0; i < way.Marks.Count; i++)
            taken.Add(DayMark(way.Marks[i], ActiveOutfit.Company!.Date.AddDays(i + 1), i == way.Marks.Count - 1, taken));
    }

    private MapArea DayMark(MapPoint at, CalendarDate day, bool end, IReadOnlyList<MapArea> taken)
    {
        var box = MapBox.Create(_template, _dayLayer, "MercHavoc.Day", Formats.Day(day), DayMarkFill, NativeWidgets.SelectedColor);
        if (box.Frame != null)
            box.Frame.color = NativeWidgets.SelectedColor;
        box.Text.fontSize = DayMarkFont;
        box.LetPointerThrough();
        var size = new Vector2(Mathf.Ceil(box.Text.preferredWidth) + 2f * DayMarkPadding, DayMarkHeight);
        var area = ContractMap.Day(at, end, size.x, size.y, taken, Bounds());
        box.Place(Vector2.zero, new Vector2((float)area.Center.X, (float)area.Center.Y), size);
        return area;
    }

    // The map works without its fills.
    private SectorFills? Fill(World world)
    {
        try
        {
            return SectorFills.Create(world, Crosshair);
        }
        catch (Exception e)
        {
            ContractBoardMap.Logger.Error("Failed to fill the strategic map's sectors", e);
            return null;
        }
    }

    private RectTransform Layer(string name)
    {
        var layer = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        layer.SetParent(transform, false);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.offsetMin = layer.offsetMax = Vector2.zero;
        return layer;
    }

    // Covers the crosshair's rect, so a pin's anchored position from the bottom-left corner is its map location.
    private void AlignWithOrigin()
    {
        var rect = (RectTransform)transform;
        var parent = (RectTransform)rect.parent;
        ((RectTransform)Crosshair.transform).GetWorldCorners(Corners);
        Vector2 min = parent.InverseTransformPoint(Corners[0]);
        Vector2 max = parent.InverseTransformPoint(Corners[2]);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = min - parent.rect.min;
        rect.sizeDelta = max - min;
    }

    // The map up to the list.
    private MapArea Bounds() =>
        new(new MapPoint(EdgeMargin, EdgeMargin), new MapPoint(OfferList.Left - EdgeMargin, ((RectTransform)transform).rect.height - EdgeMargin));

    private List<MapArea> LabelAreas() => _labels.Values.Select(l => Area(l.Rect)).ToList();

    // What a box covers, in map units.
    private MapArea Area(RectTransform rect)
    {
        rect.GetWorldCorners(Corners);
        var min = transform.InverseTransformPoint(Corners[0]);
        var max = transform.InverseTransformPoint(Corners[2]);
        return new MapArea(new MapPoint(min.x, min.y), new MapPoint(max.x, max.y));
    }
}
