using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The contract board's marks on the strategic map: a count box on the corner of each region note with contracts,
///     the other notes dimmed and unclickable (a <see cref="CanvasGroup" />, since <c>LocationNote.SetButtonStatus</c>
///     rewrites the note's colour and button every frame), and a pin per map with contracts at its
///     <c>MapData.MapLocation</c>, clear of the notes. Pins are drawn on an object over the region notes that covers the
///     crosshair's rect (<see cref="SelectedLocationLineRenderers" />), whose bottom-left corner is the origin of map
///     locations. Count boxes and pins are copies of a region note. Rebuilt each time the map is shown.
/// </summary>
[Feature(ContractBoardMap.FeatureName)]
[RequiresMember(typeof(LocationNote), nameof(LocationNote._targetImage))]
[RequiresMember(typeof(LocationNote), nameof(LocationNote._content))]
[RequiresMember(typeof(MissionSelector), nameof(MissionSelector._availableColor))]
internal sealed class ContractMapView : MonoBehaviour
{
    private const float DimmedAlpha = 0.3f;
    private const float PinSize = 34f;
    private const float CountScale = 0.65f;
    private const double PinSpacing = 38;
    private const string ModPrefix = "MercHavoc.";

    /// <summary>The text colour on a pin, which is filled with <see cref="NativeWidgets.SelectedColor" />.</summary>
    private static readonly Color PinTextColor = new(0.1f, 0.1f, 0.1f);

    private static readonly Vector3[] Corners = new Vector3[4];

    private readonly List<GameObject> _added = [];
    private readonly Dictionary<string, int> _regionCounts = new();
    private List<LocationNote> _notes = [];
    private Color _countColor;
    private bool _dirty;

    /// <summary>The region notes shown.</summary>
    public IReadOnlyList<LocationNote> Notes => _notes;

    /// <summary>The map's crosshair, whose rect the view covers.</summary>
    public SelectedLocationLineRenderers Crosshair { get; private set; } = null!;

    /// <summary>The region popup, or null when the map has none.</summary>
    public MissionPanelHandler? Popup { get; private set; }

    /// <summary>Whether the map's notes and pins take input; off while a window covers them, so navigation keys stay in it.</summary>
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

    /// <summary>The contracts of each region note with missions, by note name.</summary>
    public IReadOnlyDictionary<string, int> RegionCounts => _regionCounts;

    /// <summary>Adds the view over the region notes' container, after it, and shows it.</summary>
    public static ContractMapView Create(List<LocationNote> notes, SelectedLocationLineRenderers crosshair, MissionPanelHandler? popup)
    {
        var buttons = notes[0].transform.parent;
        var gameObject = new GameObject($"{ModPrefix}ContractPins", typeof(RectTransform));
        gameObject.SetActive(false);
        gameObject.transform.SetParent(buttons.parent, false);
        gameObject.transform.SetSiblingIndex(buttons.GetSiblingIndex() + 1);
        var view = gameObject.AddComponent<ContractMapView>();
        view._notes = notes;
        view.Crosshair = crosshair;
        view._countColor = AvailableColor(notes[0], popup);
        view.Popup = popup;
        gameObject.SetActive(true);
        return view;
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
        foreach (var added in _added.Where(a => a != null))
        {
            added.SetActive(false);
            Destroy(added);
        }

        _added.Clear();
        _regionCounts.Clear();
        Pins = [];
        AlignWithOrigin();

        IReadOnlyList<Contract> board;
        try
        {
            board = OutfitContracts.Board();
        }
        catch (InvalidOperationException e)
        {
            ContractBoardMap.Logger.Warn($"The strategic map shows no contracts: {e.Message}");
            foreach (var note in _notes)
                Dim(note, false);
            return;
        }

        foreach (var note in _notes)
        {
            var missions = note._missions.Where(m => m != null).Select(m => m.name).ToList();
            var count = ContractMap.Contracts(board, missions).Count;
            if (missions.Count > 0)
                _regionCounts[note.name] = count;
            Dim(note, count == 0);
            if (count > 0)
                _added.Add(Badge(note, count));
        }

        var template = _notes.FirstOrDefault(n => _regionCounts.TryGetValue(n.name, out var c) && c > 0);
        if (template == null)
            template = _notes[0];
        Pins = ContractMap.Pins(board, Sites(board), PinSpacing, Labels());
        foreach (var pin in Pins)
            _added.Add(Pin(template, pin));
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

    // The region notes shown and their count boxes, in map units.
    private List<MapArea> Labels()
    {
        var labels = _notes.Where(n => n._content.activeInHierarchy).Select(n => (RectTransform)n._content.transform)
            .Concat(_added.Where(a => a != null).Select(a => (RectTransform)a.transform));
        return labels.Select(Area).ToList();
    }

    private MapArea Area(RectTransform rect)
    {
        rect.GetWorldCorners(Corners);
        var min = transform.InverseTransformPoint(Corners[0]);
        var max = transform.InverseTransformPoint(Corners[2]);
        return new MapArea(new MapPoint(min.x, min.y), new MapPoint(max.x, max.y));
    }

    // The colour the popup's mission buttons show an available mission in, else the note's own.
    private static Color AvailableColor(LocationNote note, MissionPanelHandler? popup)
    {
        var list = popup == null ? null : popup.GetComponentInChildren<MissionListBuilder>(true);
        var selector = list == null || list.ListItemPrefab == null ? null : list.ListItemPrefab.GetComponentInChildren<MissionSelector>(true);
        if (selector != null)
            return selector._availableColor;
        return note._targetImage != null ? note._targetImage.color : Color.gray;
    }

    private static Dictionary<string, MissionSite> Sites(IReadOnlyList<Contract> board)
    {
        var sites = new Dictionary<string, MissionSite>();
        foreach (var contract in board)
        {
            var mission = MissionTemplates.Find(contract.Mission);
            if (mission != null && mission.MapData != null)
                sites[contract.Mission] = new MissionSite(mission.MapData.name, new MapPoint(mission.MapData.MapLocation.x, mission.MapData.MapLocation.y));
            else
                ContractBoardMap.Logger.Warn($"Contract '{contract.Name}' has no map on the strategic map (mission '{contract.Mission}'); it gets no pin");
        }

        return sites;
    }

    private static void Dim(LocationNote note, bool dimmed)
    {
        var group = note.GetComponent<CanvasGroup>();
        if (group == null)
            group = note.gameObject.AddComponent<CanvasGroup>();
        group.alpha = dimmed ? DimmedAlpha : 1f;
        group.interactable = group.blocksRaycasts = !dimmed;
    }

    // A count box on the note's top-right corner, where it clears neighbouring notes; a click on it reaches the note's button.
    private GameObject Badge(LocationNote note, int count)
    {
        var content = (RectTransform)note._content.transform;
        var box = CountBox(note, $"{ModPrefix}ContractCount", count, false, _countColor, Color.white);
        NativeClone.Place(box, content);
        var rect = (RectTransform)box.transform;
        var size = content.rect.height * CountScale;
        rect.anchorMin = rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(size, size);
        return box;
    }

    private GameObject Pin(LocationNote template, ContractPin pin)
    {
        var box = CountBox(template, $"{ModPrefix}ContractPin {pin.Map}", pin.Contracts.Count, true, NativeWidgets.SelectedColor, PinTextColor);
        NativeClone.Place(box, transform);
        var rect = (RectTransform)box.transform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2((float)pin.Position.X, (float)pin.Position.Y);
        rect.sizeDelta = new Vector2(PinSize, PinSize);
        box.GetComponent<Button>().onClick.AddListener(() => ContractPopup.Refuse(MenuAction.Run(() => ContractBoardMap.Open(pin), ContractBoardMap.Logger)));
        return box;
    }

    // A copy of the note, its content filling it, with the count as its text. Without a button, clicks pass to the parent.
    private static GameObject CountBox(LocationNote note, string name, int count, bool button, Color fill, Color textColor)
    {
        var contentPath = PathIn(note.transform, note._content.transform);
        var backgroundPath = note._targetImage == null ? null : PathIn(note.transform, note._targetImage.transform);
        var copy = NativeClone.Stage(note.gameObject, name);
        foreach (var added in copy.GetComponentsInChildren<Transform>(true).Where(t => t != copy.transform && t.name.StartsWith(ModPrefix, StringComparison.Ordinal)).ToList())
            if (added != null)
                DestroyImmediate(added.gameObject);
        var group = copy.GetComponent<CanvasGroup>();
        if (group != null)
            DestroyImmediate(group);
        NativeClone.Strip(copy);
        if (!button)
        {
            DestroyImmediate(copy.GetComponent<ButtonDataSetter>());
            DestroyImmediate(copy.GetComponent<Button>());
        }

        var content = (RectTransform)Walk(copy.transform, contentPath);
        content.gameObject.SetActive(true);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 0.5f);
        content.offsetMin = content.offsetMax = Vector2.zero;

        var background = backgroundPath == null ? null : Walk(copy.transform, backgroundPath).GetComponent<Image>();
        if (background != null)
            background.color = fill;

        var text = content.GetComponentInChildren<TMP_Text>(true);
        text.text = count.ToString();
        text.color = textColor;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.margin = Vector4.zero;
        text.raycastTarget = false;
        return copy;
    }

    // The sibling indices from root down to child; names repeat within the game's parts.
    private static List<int> PathIn(Transform root, Transform child)
    {
        var path = new List<int>();
        for (var t = child; t != null && t != root; t = t.parent)
            path.Insert(0, t.GetSiblingIndex());
        return path;
    }

    private static Transform Walk(Transform root, List<int> path) => path.Aggregate(root, (t, index) => t.GetChild(index));
}
