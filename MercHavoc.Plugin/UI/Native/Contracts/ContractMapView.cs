using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Worlds;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The strategic map's sectors with the contract board on them: the fills under the outlines (<see cref="SectorFills" />),
///     a label a sector with its contracts (<see cref="SectorLabel" />), the key (<see cref="SectorKey" />) and a pin per map
///     with contracts at its place, clear of the labels. The crosshair rests where the outfit stands. All but the fills is on
///     an object in the place of the game's region notes, which it hides, covering the crosshair's rect
///     (<see cref="SelectedLocationLineRenderers" />), whose bottom-left corner is the origin of map locations. Brought up to
///     date each time the map is shown.
/// </summary>
[Feature(ContractBoardMap.FeatureName)]
internal sealed class ContractMapView : MonoBehaviour
{
    private const float PinSize = 34f;
    private const double PinSpacing = 38;

    /// <summary>The text colour on a pin, which is filled with <see cref="NativeWidgets.SelectedColor" />.</summary>
    private static readonly Color PinTextColor = new(0.1f, 0.1f, 0.1f);

    private static readonly Vector3[] Corners = new Vector3[4];

    private readonly List<GameObject> _pins = [];
    private readonly Dictionary<string, SectorLabel> _labels = new();
    private readonly Dictionary<string, int> _contracts = new();
    private readonly Dictionary<string, SectorState> _preview = new();
    private LocationNote _template = null!;
    private GameObject? _key;
    private SectorFills? _fills;
    private bool _dirty;

    /// <summary>The map's crosshair, whose rect the view covers.</summary>
    public SelectedLocationLineRenderers Crosshair { get; private set; } = null!;

    /// <summary>The region popup, or null when the map has none.</summary>
    public MissionPanelHandler? Popup { get; private set; }

    /// <summary>Whether the map's labels and pins take input; off while a window covers them, so navigation keys stay in it.</summary>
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

    /// <summary>The pins shown, in board order.</summary>
    public IReadOnlyList<ContractPin> Pins { get; private set; } = [];

    /// <summary>The contracts in each sector, by sector id.</summary>
    public IReadOnlyDictionary<string, int> Contracts => _contracts;

    /// <summary>
    ///     Adds the view in the place of the region notes, whose container it switches off, and shows it. Its boxes are copies of
    ///     <paramref name="note" />.
    /// </summary>
    public static ContractMapView Create(LocationNote note, SelectedLocationLineRenderers crosshair, MissionPanelHandler? popup)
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
        view.Popup = popup;
        gameObject.SetActive(true);
        return view;
    }

    /// <summary>Shows the sector with <paramref name="id" /> in <paramref name="state" /> until the menu is left, whoever holds it.</summary>
    public void Preview(string id, SectorState state)
    {
        _preview[id] = state;
        _dirty = true;
    }

    private void OnEnable() => _dirty = true;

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
        foreach (var pin in _pins)
        {
            pin.SetActive(false);
            Destroy(pin);
        }

        _pins.Clear();
        _contracts.Clear();
        Pins = [];
        AlignWithOrigin();
        if (ContractRules.World is not { } world)
            return;

        IReadOnlyList<Contract> board = [];
        try
        {
            board = OutfitContracts.Board();
            var stand = OutfitWorld.Sector.Stand;
            Crosshair.UpdateLineLocation((float)stand.X, (float)stand.Y);
        }
        catch (InvalidOperationException e)
        {
            ContractBoardMap.Logger.Warn($"The strategic map shows no contracts: {e.Message}");
        }

        ShowSectors(world, board);
        Pins = ContractMap.Pins(board, Site, PinSpacing, _labels.Values.SelectMany(l => new[] { l.Parts.Box, l.Parts.Count }).OfType<RectTransform>().Select(Area).ToList());
        foreach (var pin in Pins)
            _pins.Add(Pin(pin));
    }

    private void ShowSectors(World world, IReadOnlyList<Contract> board)
    {
        var states = OutfitWorld.States.ToDictionary(s => s.Key, s => _preview.TryGetValue(s.Key, out var preview) ? preview : s.Value);
        if (_labels.Count == 0)
        {
            _fills = Fill(world);
            foreach (var sector in world.Sectors)
                _labels[sector.Id] = new SectorLabel(_template, transform, sector,
                    () => ContractPopup.Refuse(MenuAction.Run(() => ContractBoardMap.Open(sector), ContractBoardMap.Logger)));
        }

        _fills?.Show(states);
        foreach (var sector in world.Sectors)
        {
            _contracts[sector.Id] = board.Count(c => ContractBoardMap.SectorOf(c) == sector);
            _labels[sector.Id].Show(states[sector.Id], _contracts[sector.Id]);
        }

        if (_key != null)
            Destroy(_key);
        _key = SectorKey.Create(transform, world, states);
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

    // What a label covers, in map units.
    private MapArea Area(RectTransform rect)
    {
        rect.GetWorldCorners(Corners);
        var min = transform.InverseTransformPoint(Corners[0]);
        var max = transform.InverseTransformPoint(Corners[2]);
        return new MapArea(new MapPoint(min.x, min.y), new MapPoint(max.x, max.y));
    }

    private static MissionSite? Site(Contract contract)
    {
        if (OutfitWorld.World.PlaceOf(contract.Map, contract.Layout) is { } place)
            return new MissionSite(place.Map, place.At);
        ContractBoardMap.Logger.Warn($"Contract '{contract.Name}' has no place on the strategic map (map '{contract.Map}'); it gets no pin");
        return null;
    }

    private GameObject Pin(ContractPin pin)
    {
        var box = MapBox.Create(_template, transform, $"MercHavoc.ContractPin {pin.Map}", pin.Contracts.Count.ToString(), NativeWidgets.SelectedColor, PinTextColor);
        box.Place(Vector2.zero, new Vector2((float)pin.Position.X, (float)pin.Position.Y), new Vector2(PinSize, PinSize));
        box.Button.onClick.AddListener(() => ContractPopup.Refuse(MenuAction.Run(() => ContractBoardMap.Open(pin), ContractBoardMap.Logger)));
        return box.Rect.gameObject;
    }
}
