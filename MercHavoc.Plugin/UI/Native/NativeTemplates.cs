using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The parts of the main game menu the native widgets are copied from, found in the Engineering tab: its item list
///     (<see cref="WorkshopNodeListBuilder" />) and its item card (<see cref="UnlockInformationPanelHandler" />), and in
///     the escape menu's settings (<see cref="SettingsPanel" />). Each is
///     found by component type where one marks it, else by its name under a typed parent. Scene parts are kept as
///     inactive copies that outlast their scene, each in a holder the size of its parent, so the widgets also work in the
///     scenes loaded after the menu (a mission's end screen) and on later visits, until they are made again or cleared.
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(UnlockInformationPanelHandler), nameof(UnlockInformationPanelHandler._itemDescriptionText))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._resolutionDropdown))]
internal sealed class NativeTemplates
{
    private static readonly List<GameObject> Kept = [];
    private static Transform? _keptRoot;
    private static (int Width, int Height, string? Language) _madeFor;

    private readonly IReadOnlyCollection<GameObject> _parts;

    private NativeTemplates(IReadOnlyDictionary<string, GameObject> parts, GridLayoutGroup tileGrid)
    {
        _parts = parts.Values.ToList();
        Button = parts[nameof(Button)];
        FilterButton = parts[nameof(FilterButton)];
        Dropdown = parts[nameof(Dropdown)];
        Text = parts[nameof(Text)];
        Header = parts[nameof(Header)];
        SubHeader = parts[nameof(SubHeader)];
        PropertyRow = parts[nameof(PropertyRow)];
        PropertiesList = parts[nameof(PropertiesList)];
        ItemInformation = parts[nameof(ItemInformation)];
        ScrollList = parts[nameof(ScrollList)];
        Tile = parts[nameof(Tile)];
        Backdrop = parts[nameof(Backdrop)];
        TileGrid = tileGrid;
    }

    /// <summary>The templates of the main game menu resolved last, or null when they were not all found or were cleared.</summary>
    public static NativeTemplates? Current { get; private set; }

    /// <summary>The item card's Close button (white, 18-point label).</summary>
    public GameObject Button { get; }

    /// <summary>The item list's Vehicles filter button (grey, 18-point label).</summary>
    public GameObject FilterButton { get; }

    /// <summary>The settings' resolution dropdown.</summary>
    public GameObject Dropdown { get; }

    /// <summary>The item card's description text (white, 18 point).</summary>
    public GameObject Text { get; }

    /// <summary>The item card's Description window header: a white bar with a dark 18-point title.</summary>
    public GameObject Header { get; }

    /// <summary>The stat card's sub-header row prefab (<see cref="ItemPropertiesList.SubHeaderPrefab" />).</summary>
    public GameObject SubHeader { get; }

    /// <summary>The stat card's property row prefab (<see cref="ItemPropertiesList" /> list item), name and value.</summary>
    public GameObject PropertyRow { get; }

    /// <summary>The stat card's list of an item's extra properties (<see cref="ItemPropertiesList" />).</summary>
    public GameObject PropertiesList { get; }

    /// <summary>The stat card's rows (<see cref="ItemInformationPanel" />): type, size and the stats of each kind of item.</summary>
    public GameObject ItemInformation { get; }

    /// <summary>The item list's scroll view: an empty masked viewport with a vertical scrollbar.</summary>
    public GameObject ScrollList { get; }

    /// <summary>The item list's tile prefab (<c>ResearchNoteCard</c>, with <see cref="UiResearchNoteHandler" />).</summary>
    public GameObject Tile { get; }

    /// <summary>The Engineering tab's window behind the item card (background, border, grid lines).</summary>
    public GameObject Backdrop { get; }

    /// <summary>The item list's tile grid, for its cell size and spacing.</summary>
    public GridLayoutGroup TileGrid { get; }

    // False once Unity has destroyed a copy or unloaded a prefab.
    private bool IsWhole => TileGrid != null && _parts.All(part => part != null);

    /// <summary>Forgets the templates and destroys the copies kept of their scene parts.</summary>
    public static void Clear()
    {
        Current = null;
        NativeClone.Forget();
        foreach (var kept in Kept.Where(k => k != null))
            Object.Destroy(kept);
        Kept.Clear();
    }

    /// <summary>
    ///     Finds the templates among <paramref name="transforms" /> (a scene's objects, inactive ones included) and makes
    ///     them <see cref="Current" />; returns the names of the missing ones, empty when all were found. The templates of an
    ///     earlier visit are kept while they are whole and the screen's size and the language are the ones they were made
    ///     for, as making them copies tens of thousands of components.
    /// </summary>
    public static IReadOnlyList<string> Resolve(IReadOnlyList<Transform> transforms)
    {
        var wanted = (Screen.width, Screen.height, LocalizationSettings.SelectedLocale == null ? null : LocalizationSettings.SelectedLocale.Identifier.Code);
        if (Current is { IsWhole: true } && _madeFor == wanted)
            return [];

        Clear();
        _madeFor = wanted;
        var list = transforms.Select(t => t.GetComponent<WorkshopNodeListBuilder>()).FirstOrDefault(c => c != null);
        var card = list == null || list.transform.parent == null
            ? null
            : list.transform.parent.GetComponentInChildren<UnlockInformationPanelHandler>(true);
        var tiles = list == null
            ? null
            : list.GetComponentsInChildren<PrefabList>(true).FirstOrDefault(p => p.ListItemPrefab != null && p.ListItemPrefab.GetComponent<UiResearchNoteHandler>() != null);
        var properties = card == null
            ? null
            : card.GetComponentsInChildren<ItemPropertiesList>(true).FirstOrDefault(p =>
                p.ListItemPrefab != null && p.ListItemPrefab.GetComponentInChildren<ItemPropertyCardHandler>(true) != null);
        var description = card == null || card._itemDescriptionText == null ? null : card._itemDescriptionText.gameObject;

        var parts = new Dictionary<string, GameObject?>
        {
            [nameof(Button)] = Named<Button>(card, "CloseButton"),
            [nameof(FilterButton)] = Named<Button>(list, "VehiclesButton"),
            [nameof(Dropdown)] = ObjectOf(transforms.Select(t => t.GetComponent<SettingsPanel>())
                .Where(settings => settings != null)
                .Select(settings => settings._resolutionDropdown)
                .FirstOrDefault(dropdown => dropdown != null)),
            [nameof(Text)] = description,
            [nameof(Header)] = WindowHeader(description),
            [nameof(SubHeader)] = properties == null ? null : properties.SubHeaderPrefab,
            [nameof(PropertyRow)] = properties == null ? null : properties.ListItemPrefab,
            [nameof(PropertiesList)] = properties == null ? null : properties.gameObject,
            [nameof(ItemInformation)] = card == null ? null : ObjectOf(card.GetComponentInChildren<ItemInformationPanel>(true)),
            [nameof(ScrollList)] = list == null ? null : ObjectOf(list.GetComponentInChildren<ScrollRect>(true)),
            [nameof(Tile)] = tiles == null ? null : tiles.ListItemPrefab,
            [nameof(Backdrop)] = card == null || card.transform.parent == null ? null : card.transform.parent.gameObject
        };
        var grid = tiles == null ? null : tiles.GetComponent<GridLayoutGroup>();

        var missing = parts.Where(p => p.Value == null).Select(p => p.Key).ToList();
        if (grid == null)
            missing.Add(nameof(TileGrid));
        if (missing.Count == 0)
            Current = new NativeTemplates(parts.ToDictionary(p => p.Key, p => Keep(p.Value!, p.Key)), KeepGrid(grid!));
        return missing;
    }

    // A copy of a scene part in an inactive holder that outlasts the scene, so no script of it wakes; the holder has the
    // size of the part's parent, so the copy's rect stays the part's. Assets (prefabs) are kept as they are.
    private static GameObject Keep(GameObject part, string name)
    {
        if (!part.scene.IsValid())
            return part;

        var holder = (RectTransform)new GameObject($"MercHavoc.Template {name}", typeof(RectTransform)).transform;
        holder.SetParent(KeptRoot(), false);
        holder.sizeDelta = part.transform.parent is RectTransform parent ? parent.rect.size : Vector2.zero;
        Kept.Add(holder.gameObject);
        var copy = Object.Instantiate(part, holder, false);
        copy.name = part.name;
        if (name == nameof(ScrollList))
            EmptyViewport(copy);
        return copy;
    }

    // The scroll view without the list it showed: a copy of an item list with hundreds of entries takes seconds to make.
    private static void EmptyViewport(GameObject scrollView)
    {
        var viewport = scrollView.GetComponent<ScrollRect>().viewport;
        for (var i = viewport.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(viewport.GetChild(i).gameObject);
    }

    // The tile grid's cell size and spacing, on a grid of its own that outlasts the scene.
    private static GridLayoutGroup KeepGrid(GridLayoutGroup grid)
    {
        var kept = new GameObject("MercHavoc.Template TileGrid", typeof(RectTransform));
        kept.transform.SetParent(KeptRoot(), false);
        Kept.Add(kept);
        var copy = kept.AddComponent<GridLayoutGroup>();
        copy.cellSize = grid.cellSize;
        copy.spacing = grid.spacing;
        return copy;
    }

    private static Transform KeptRoot()
    {
        if (_keptRoot != null)
            return _keptRoot;

        var root = new GameObject("MercHavoc.NativeTemplates") { hideFlags = HideFlags.HideAndDontSave };
        root.SetActive(false);
        Object.DontDestroyOnLoad(root);
        _keptRoot = root.transform;
        return _keptRoot;
    }

    private static GameObject? Named<T>(Component? root, string name) where T : Component =>
        root == null ? null : ObjectOf(root.GetComponentsInChildren<T>(true).FirstOrDefault(c => c.name == name));

    private static GameObject? ObjectOf(Component? component) => component == null ? null : component.gameObject;

    // The header bar of the window the description text sits in: Window/Content/Text next to Window/Header.
    private static GameObject? WindowHeader(GameObject? description)
    {
        var window = description == null || description.transform.parent == null ? null : description.transform.parent.parent;
        var header = window == null ? null : window.Find("Header");
        return header != null && header.GetComponent<Image>() != null && header.GetComponentInChildren<TMP_Text>(true) != null
            ? header.gameObject
            : null;
    }
}
