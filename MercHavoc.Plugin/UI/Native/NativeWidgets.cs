using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using MercHavoc.Plugin.Scenarios;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The native widget kit: parts copied from the main game menu (<see cref="NativeTemplates" />) through
///     <see cref="NativeClone" />, in the game's font, colours and button sounds, laid out by the kit's own
///     <see cref="Column" />, <see cref="Row" />, <see cref="ScrollList" /> and <see cref="TileGrid" /> containers.
///     Widgets take their height from the part they copy and the width their container gives them; adjust either
///     through <see cref="Layout" />. Usable once the main game menu has resolved the templates, there and in
///     the scenes loaded after it (a mission's end screen).
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._itemPropertyTypeData))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler.UpdatePropertyType))]
[RequiresMember(typeof(ItemPropertiesList), nameof(ItemPropertiesList._verticalLayoutGroup))]
// The handler members PropertyRowFit uses.
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._nameText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._valueText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._rectTransform))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._startHeight))]
internal static class NativeWidgets
{
    private const float DefaultSpacing = 6f;
    private const float TitleSize = 30f;
    private const string AccentName = "MercHavoc.Accent";
    private const float AccentWidth = 5f;

    // The space between a scroll list's content and its vertical scroll bar.
    private const float ScrollbarGap = 6f;

    // A bar's height, as a text line's, and those of its track and its ticks.
    private const float BarHeight = 24f;
    private const float TrackHeight = 12f;
    private const float TickHeight = 18f;
    private const float TickWidth = 2f;

    private static readonly Color TrackColor = new(1f, 1f, 1f, 0.15f);
    private static readonly Color TickColor = new(1f, 1f, 1f, 0.5f);

    /// <summary>The colour of a refused action's message.</summary>
    public static readonly Color RefusalColor = new(1f, 0.45f, 0.4f);

    /// <summary>The colour of secondary text.</summary>
    public static readonly Color MutedColor = new(0.7f, 0.7f, 0.7f);

    /// <summary>The colour of a thin rule between parts of a screen.</summary>
    public static readonly Color RuleColor = new(0.7f, 0.7f, 0.7f, 0.45f);

    /// <summary>The fill of a selected filter button, the orange the game marks an unlockable item with.</summary>
    public static readonly Color SelectedColor = new(0.96f, 0.64f, 0.13f);

    /// <summary>
    ///     A unit's label for a widget's text: its number, shaded to half the text's opacity so the name stands out, then its
    ///     name.
    /// </summary>
    public static string UnitLabel(UnitInstance unit) => $"<alpha=#80>#{unit.Id}<alpha=#FF> {unit.Name}";

    private static NativeTemplates Templates =>
        NativeTemplates.Current ?? throw new InvalidOperationException("The native menu widgets are only available once the native menu tabs were installed.");

    /// <summary>
    ///     A container that stacks its children top to bottom at their preferred heights, each as wide as it is, or, without
    ///     <paramref name="expandWidth" />, at its preferred width, left-aligned.
    /// </summary>
    public static RectTransform Column(Transform parent, float spacing = DefaultSpacing, bool expandWidth = true) =>
        Group<VerticalLayoutGroup>(parent, "MercHavoc.Column", spacing, expandWidth);

    /// <summary>
    ///     A container that places its children left to right at the height of the tallest, sharing its width, or, without
    ///     <paramref name="expandWidth" />, each at its preferred width from the left.
    /// </summary>
    public static RectTransform Row(Transform parent, float spacing = DefaultSpacing, bool expandWidth = true) =>
        Group<HorizontalLayoutGroup>(parent, "MercHavoc.Row", spacing, expandWidth);

    /// <summary>
    ///     A scroll view filling the space its container leaves, copied from the Engineering tab's item list; returns the
    ///     content to add widgets to, which stacks them like a <see cref="Column" />.
    /// </summary>
    public static RectTransform ScrollList(Transform parent, float spacing = DefaultSpacing)
    {
        var (prepared, _) = NativeClone.Prepare<object?>(Templates.ScrollList, "scroll list", PrepareScrollList);
        var copy = NativeClone.Stage(prepared, "MercHavoc.ScrollList");
        var content = copy.GetComponent<ScrollRect>().content;
        Configure(content.GetComponent<VerticalLayoutGroup>(), spacing, true);

        NativeClone.Place(copy, parent);
        Stretch((RectTransform)copy.transform);
        var layout = Layout(copy);
        layout.flexibleWidth = layout.flexibleHeight = 1f;
        layout.minHeight = 120f;
        return content;
    }

    // The scroll view without game behaviour, a transparent background and a content stacking its widgets.
    private static object? PrepareScrollList(GameObject copy)
    {
        NativeClone.Strip(copy);
        var scroll = copy.GetComponent<ScrollRect>();
        // The list's grey background is made transparent; it still catches the scroll wheel between widgets.
        var background = copy.GetComponent<Image>();
        if (background != null)
            background.color = Color.clear;
        var viewport = scroll.viewport;
        scroll.horizontal = false;
        if (scroll.horizontalScrollbar != null)
            scroll.horizontalScrollbar.gameObject.SetActive(false);
        scroll.horizontalScrollbar = null;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        Stretch(viewport);
        // While the bar shows, the scroll view narrows the viewport by the bar's width and spacing about its pivot;
        // pivoted at its top left, the viewport gives up that width on the bar's side only.
        viewport.pivot = new Vector2(0f, 1f);
        scroll.verticalScrollbarSpacing = ScrollbarGap;
        var content = NewRect(viewport, "MercHavoc.ScrollContent");
        scroll.content = content;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        Configure(content.gameObject.AddComponent<VerticalLayoutGroup>(), DefaultSpacing, true);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ScrollListFit.Attach(scroll);
        return null;
    }

    /// <summary>A grid of <see cref="Tile" />s, <paramref name="columns" /> wide, in the Engineering tab's cell size and spacing.</summary>
    public static RectTransform TileGrid(Transform parent, int columns = 3)
    {
        var template = Templates.TileGrid;
        var rect = NewRect(parent, "MercHavoc.TileGrid");
        var grid = rect.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = template.cellSize;
        grid.spacing = template.spacing;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = columns;
        grid.childAlignment = TextAnchor.UpperLeft;
        return rect;
    }

    /// <summary>
    ///     The card's white button, for actions, as wide as its container, running <paramref name="onClick" /> with the
    ///     game's click sound; it lights up under the pointer (<see cref="ButtonStyle.Action" />).
    /// </summary>
    public static Button Button(Transform parent, string label, Action onClick, bool interactable = true) =>
        MakeButton(Templates.Button, parent, label, onClick, (button, _) =>
        {
            ButtonStyle.Action.Apply(button);
            button.interactable = interactable;
        });

    /// <summary>
    ///     A button for an action beside the main ones, as wide as its container: white text on a faint fill
    ///     (<see cref="ButtonStyle.Secondary" />), muted while it is off.
    /// </summary>
    public static Button SecondaryButton(Transform parent, string label, Action onClick, bool interactable = true) =>
        BareButton(parent, label, onClick, (button, text) =>
        {
            text.color = interactable ? Color.white : MutedColor * new Color(1f, 1f, 1f, 0.6f);
            ButtonStyle.Secondary.Apply(button);
            button.interactable = interactable;
        });

    /// <summary>Changes the label of <paramref name="button" />.</summary>
    public static void SetLabel(Button button, string label)
    {
        button.name = $"MercHavoc.Button {label}";
        button.GetComponentInChildren<TMP_Text>(true).text = label;
    }

    /// <summary>
    ///     The item list's filter button, for filters; a <paramref name="selected" /> one is filled with
    ///     <see cref="SelectedColor" />, without hover or press tints, so it differs from a disabled button. Pressing it
    ///     runs <paramref name="onClick" /> as for any other.
    /// </summary>
    public static Button FilterButton(Transform parent, string label, Action onClick, bool selected = false)
    {
        var button = MakeButton(Templates.FilterButton, parent, label, onClick);
        if (selected)
            Mark(button, true);
        return button;
    }

    /// <summary>
    ///     Adds a <see cref="FilterButton" /> per value of the enum <typeparamref name="T" /> to <paramref name="parent" />,
    ///     the <paramref name="selected" /> one marked; pressing one runs <paramref name="onClick" /> with its value. Returns
    ///     what moves the mark.
    /// </summary>
    public static SelectionMarks<T> FilterButtons<T>(Transform parent, T selected, Action<T> onClick) where T : struct, Enum
    {
        var buttons = ((T[])Enum.GetValues(typeof(T))).ToDictionary(value => value,
            value => FilterButton(parent, value.ToString(), () => onClick(value), EqualityComparer<T>.Default.Equals(value, selected)));
        return new SelectionMarks<T>(selected, (value, marked) => Mark(buttons[value], marked));
    }

    /// <summary>
    ///     A copy of the filter button for a control with a look of its own, which <paramref name="style" /> gives the button
    ///     and its text before they are shown. A layout group on it lays out the text and leaves the fill, its target graphic.
    /// </summary>
    internal static Button BareButton(Transform parent, string label, Action onClick, Action<Button, TMP_Text> style) =>
        MakeButton(Templates.FilterButton, parent, label, onClick, (button, text) =>
        {
            Layout(button.targetGraphic).ignoreLayout = true;
            style(button, text);
        });

    /// <summary>Fills <paramref name="control" /> with <see cref="SelectedColor" />, without hover or press tints, or returns it to its own fill.</summary>
    public static void Mark(Selectable control, bool selected)
    {
        var fill = control.targetGraphic;
        if (fill == null)
            return;
        control.transition = selected ? Selectable.Transition.None : Selectable.Transition.ColorTint;
        fill.color = selected ? SelectedColor : Color.white;
        if (selected)
            fill.CrossFadeColor(Color.white, 0f, true, true);
    }

    /// <summary>Wrapping 18-point text in the game's text colour, or in <paramref name="color" />.</summary>
    public static TMP_Text Label(Transform parent, string text, Color? color = null)
    {
        var label = Text(Templates, parent, text, null, TextAlignmentOptions.TopLeft);
        if (color is { } c)
            label.color = c;
        return label;
    }

    /// <summary>A page's title, in the size of the menu tabs' titles.</summary>
    public static TMP_Text Title(Transform parent, string title)
    {
        var text = Label(parent, title);
        text.fontSize = TitleSize;
        return text;
    }

    /// <summary>A window header: a white bar with a dark title.</summary>
    public static TMP_Text Header(Transform parent, string title)
    {
        var template = Templates.Header;
        var copy = NativeClone.InstantiateCached(template, parent, $"MercHavoc.Header {title}");
        FixHeight(copy, template);
        var text = copy.GetComponentInChildren<TMP_Text>(true);
        text.gameObject.SetActive(true);
        text.text = title;
        return text;
    }

    /// <summary>A stat card sub-header row (centred title).</summary>
    public static ItemPropertyCardHandler SubHeader(Transform parent, string title) =>
        PropertyCard(Templates.SubHeader, parent, title, "");

    /// <summary>
    ///     A stat card row with a name and a value. The returned handler sets the row the game's way: with an
    ///     <see cref="ItemPropertyTypeData" /> for its icon and colour, or a coloured modifier.
    /// </summary>
    public static ItemPropertyCardHandler PropertyRow(Transform parent, string name, string value)
    {
        var row = PropertyCard(Templates.PropertyRow, parent, name, value);
        // Without a property type the row's colour band is black rather than the prefab's.
        row._itemPropertyTypeData = null;
        row.UpdatePropertyType();
        return row;
    }

    /// <summary>A <see cref="PropertyRow(Transform, string, string)" /> with its value in <paramref name="valueColor" />.</summary>
    public static ItemPropertyCardHandler PropertyRow(Transform parent, string name, string value, Color valueColor)
    {
        var row = PropertyRow(parent, name, value);
        row._valueText.color = valueColor;
        return row;
    }

    /// <summary>
    ///     The stat card's rows for <paramref name="item" />, filled by the game as the Engineering card shows them: type,
    ///     size, the stats of its kind (a chassis' health, armour, speed, weight and specials; a weapon's rate of fire,
    ///     magazine, reload, spread) with their icons and colours (<see cref="ItemInformationPanel.SetItemData" />), then
    ///     its extra properties (<see cref="ItemPropertiesList.BuildList" />). Returns a column holding both; add merc rows
    ///     with <see cref="PropertyRow" /> after it.
    /// </summary>
    public static RectTransform ItemProperties(Transform parent, ItemData item)
    {
        var column = Column(parent, 0f);
        column.name = "MercHavoc.ItemProperties";

        var stats = NativeClone.Stage(StatsPrepared(), "MercHavoc.ItemStats");
        var panel = stats.GetComponent<ItemInformationPanel>();
        NativeClone.Place(stats, column);

        var extras = NativeClone.Stage(ExtrasPrepared(), "MercHavoc.ItemExtras");
        var list = extras.GetComponent<ItemPropertiesList>();
        list.ContentList = extras.transform;
        NativeClone.Place(extras, column);
        // Without its layout group the list's OnGUI stops toggling it, which would lay the whole page out every frame.
        list._verticalLayoutGroup = null;

        var rows = column.gameObject.AddComponent<ItemStatRows>();
        rows.Initialize(panel, list);
        rows.Show(item);
        return column;
    }

    /// <summary>
    ///     Makes the stripped copies that tiles (<see cref="Tile" />), stat rows (<see cref="ItemProperties" />) and the
    ///     input widgets (<see cref="NativeFields.Prepare" />) are copied from, which the first of each would otherwise make.
    /// </summary>
    public static void Prepare()
    {
        NativeTile.Prepare(Templates);
        StatsPrepared();
        ExtrasPrepared();
        NativeFields.Prepare();
    }

    // The stat card's rows without game behaviour.
    private static GameObject StatsPrepared() =>
        NativeClone.Prepare<object?>(Templates.ItemInformation, "item stats", copy =>
        {
            NativeClone.Strip(copy, typeof(ItemInformationPanel), typeof(ItemPropertyCardHandler), typeof(TypeIconHandler));
            // Enabled, the panel would follow the vehicle builder's hovered cards; disabled, it shows only this item. Its
            // references to the card's name, description and extra property list are outside the copy and cleared, so the
            // extra properties come from the list copied below.
            copy.GetComponent<ItemInformationPanel>().enabled = false;
            return null;
        }).Prepared;

    // The stat card's list of extra properties without game behaviour or rows.
    private static GameObject ExtrasPrepared() =>
        NativeClone.Prepare<object?>(Templates.PropertiesList, "item extras", copy =>
        {
            NativeClone.Strip(copy, typeof(ItemPropertiesList), typeof(ItemPropertyCardHandler), typeof(TypeIconHandler));
            for (var i = copy.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);
            return null;
        }).Prepared;

    /// <summary>Empty space of <paramref name="height" /> units in a column.</summary>
    public static LayoutElement Spacer(Transform parent, float height)
    {
        var layout = Layout(NewRect(parent, "MercHavoc.Spacer"));
        layout.minHeight = layout.preferredHeight = height;
        return layout;
    }

    /// <summary>
    ///     A bar taking the rest of its row: a track with <paramref name="fill" /> from <paramref name="from" /> to
    ///     <paramref name="to" /> and a mark at each of <paramref name="ticks" />, all from 0 (left) to 1 (right). The whole
    ///     bar, a text line high, takes the pointer (<see cref="HoverCard" />).
    /// </summary>
    public static RectTransform Bar(Transform parent, float from, float to, Color fill, IEnumerable<float> ticks)
    {
        var bar = NewRect(parent, "MercHavoc.Bar");
        bar.gameObject.AddComponent<Image>().color = Color.clear;
        var layout = Layout(bar);
        layout.minHeight = layout.preferredHeight = BarHeight;
        layout.flexibleWidth = 1f;
        BarPart(bar, "MercHavoc.Track", 0f, 1f, 0f, TrackHeight, TrackColor);
        BarPart(bar, "MercHavoc.Fill", Mathf.Min(from, to), Mathf.Max(from, to), 0f, TrackHeight, fill);
        foreach (var tick in ticks)
            BarPart(bar, "MercHavoc.Tick", tick, tick, TickWidth, TickHeight, TickColor);
        return bar;
    }

    /// <summary>An item tile (see <see cref="NativeTile" />) for <paramref name="item" />, or an empty one for null.</summary>
    public static NativeTile Tile(Transform parent, ItemData? item, string caption, Action onClick) =>
        NativeTile.Create(Templates, parent, item, caption, onClick);

    /// <summary>
    ///     A unit's tile: its chassis picture tinted by its damage (<see cref="SectionPicture.OnTile" />), its
    ///     <see cref="UnitLabel" /> as the caption, its condition in whole percent as the badge in the colour of its shade
    ///     (<see cref="DamageShades" />) and, while it is in work, the Unit Bay's cogwheel with the days left.
    /// </summary>
    public static NativeTile UnitTile(Transform parent, Company company, UnitInstance unit, GameItems items, Action onClick)
    {
        var chassis = items.Find(unit.Chassis);
        var tile = ConditionBadge(Tile(parent, chassis, UnitLabel(unit), onClick), unit);
        SectionPicture.OnTile(tile, chassis, UnitDamage.Of(unit));
        if (MenuTabs.BayIcon is { } workIcon && company.StateOf(unit).DaysLeft(company.Date) is { } days)
            tile.Work(workIcon, MercText.Days(days));
        return tile;
    }

    /// <summary>Shows the condition of <paramref name="unit" /> as the badge of <paramref name="tile" />, as a <see cref="UnitTile" /> does.</summary>
    public static NativeTile ConditionBadge(NativeTile tile, UnitInstance unit) =>
        tile.Badge($"{unit.ConditionPercent}%", SectionHud.ColorOf(DamageShades.Of(unit.Condition)));

    /// <summary>Destroys what <paramref name="parent" /> holds at once; for what holds the control being pressed, see <see cref="Discard" />.</summary>
    public static void Clear(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(parent.GetChild(i).gameObject);
    }

    /// <summary>
    ///     Replaces what <paramref name="parent" /> holds (<see cref="Clear" />), a part of a page, with what
    ///     <paramref name="build" /> adds to it.
    /// </summary>
    public static void Refill(RectTransform parent, Action<RectTransform> build)
    {
        Clear(parent);
        build(parent);
    }

    /// <summary>
    ///     Takes what <paramref name="parent" /> holds off the page at once and destroys it at the end of the frame, so it can
    ///     hold the control being pressed.
    /// </summary>
    public static void Discard(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--)
        {
            var old = parent.GetChild(i).gameObject;
            old.SetActive(false);
            Object.Destroy(old);
        }
    }

    /// <summary>The layout element of <paramref name="widget" />, added if it has none, to set its size in a container.</summary>
    public static LayoutElement Layout(Component widget) => Layout(widget.gameObject);

    /// <summary>
    ///     Lays out what <paramref name="root" /> holds now, before the end of the frame, so its rects can be read. The
    ///     layout rebuilder only descends through objects with a layout group, which a page root has not, so each child
    ///     is laid out from itself.
    /// </summary>
    public static void LayOut(RectTransform root)
    {
        foreach (RectTransform child in root)
            LayoutRebuilder.ForceRebuildLayoutImmediate(child);
    }

    /// <summary>Sets a game text to <paramref name="label" /> and switches off its localisation components, which would set it back.</summary>
    public static void Relabel(TMP_Text text, string label)
    {
        foreach (var localizer in text.GetComponents<Behaviour>().Where(b => b.GetType().Namespace?.StartsWith("UnityEngine.Localization", StringComparison.Ordinal) == true))
            localizer.enabled = false;
        text.text = label;
    }

    /// <summary>The Engineering tab's window (dark background and border), stretched over <paramref name="parent" />.</summary>
    internal static RectTransform Backdrop(Transform parent)
    {
        var (prepared, _) = NativeClone.Prepare<object?>(Templates.Backdrop, "backdrop", PrepareBackdrop);
        var copy = NativeClone.Stage(prepared, "MercHavoc.Backdrop");
        NativeClone.Place(copy, parent);
        var rect = (RectTransform)copy.transform;
        Stretch(rect);
        return rect;
    }

    // The window without game behaviour, its card, its list and its buttons.
    private static object? PrepareBackdrop(GameObject copy)
    {
        // The window's background and border are its leaf images. The parts with children are the vanilla card and
        // texts; the grid lines would show through every transparent widget, as the kit's text and rows are.
        for (var i = copy.transform.childCount - 1; i >= 0; i--)
        {
            var child = copy.transform.GetChild(i);
            if (child.childCount > 0 || child.GetComponent<Image>() == null)
                Object.DestroyImmediate(child.gameObject);
        }

        NativeClone.Strip(copy);
        foreach (var button in copy.GetComponentsInChildren<Button>(true))
            Object.DestroyImmediate(button);
        return null;
    }

    /// <summary>A copy of the template text with <paramref name="text" />, optionally resized and realigned.</summary>
    internal static TMP_Text Text(NativeTemplates templates, Transform parent, string text, float? size, TextAlignmentOptions alignment)
    {
        var copy = NativeClone.InstantiateCached(templates.Text, parent, "MercHavoc.Text");
        var label = copy.GetComponent<TMP_Text>();
        label.text = text;
        if (size is { } s)
            label.fontSize = s;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.Normal;
        // The template's margins pad it inside its window; the kit's containers space their widgets themselves.
        label.margin = Vector4.zero;
        label.raycastTarget = false;
        return label;
    }

    // A copy of a button; what style gives it shows from its first frame, as it runs before the copy is active.
    private static Button MakeButton(GameObject template, Transform parent, string label, Action onClick, Action<Button, TMP_Text>? style = null)
    {
        var (prepared, _) = NativeClone.Prepare<object?>(template, "button", stripped =>
        {
            NativeClone.Strip(stripped);
            return null;
        });
        var copy = NativeClone.Stage(prepared, $"MercHavoc.Button {label}");
        FixHeight(copy, template);
        var text = copy.GetComponentInChildren<TMP_Text>(true);
        text.gameObject.SetActive(true);
        text.text = label;
        var button = copy.GetComponent<Button>();
        button.onClick.AddListener(() => onClick());
        style?.Invoke(button, text);
        NativeClone.Place(copy, parent);
        return button;
    }

    private static ItemPropertyCardHandler PropertyCard(GameObject template, Transform parent, string name, string value)
    {
        var copy = NativeClone.InstantiateCached(template, parent, $"MercHavoc.Property {name}", typeof(ItemPropertyCardHandler), typeof(TypeIconHandler));
        FixHeight(copy, template);
        var card = copy.GetComponentInChildren<ItemPropertyCardHandler>(true);
        // The single-line height the row grows from while its name or value wraps.
        card._startHeight = Layout(copy).preferredHeight;
        card.SetItemProperty(name, value);
        PropertyRowFit.Attach((RectTransform)copy.transform, card);
        return card;
    }

    private static RectTransform Group<T>(Transform parent, string name, float spacing, bool expandWidth) where T : HorizontalOrVerticalLayoutGroup
    {
        var rect = NewRect(parent, name);
        Configure(rect.gameObject.AddComponent<T>(), spacing, expandWidth);
        Layout(rect).flexibleWidth = 1f;
        return rect;
    }

    private static void Configure(HorizontalOrVerticalLayoutGroup group, float spacing, bool expandWidth)
    {
        group.spacing = spacing;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = expandWidth;
        group.childForceExpandHeight = false;
        group.childAlignment = TextAnchor.UpperLeft;
    }

    /// <summary>A plain rectangle of <paramref name="color" /> over <paramref name="parent" />, which lets the pointer through.</summary>
    internal static RectTransform Fill(Transform parent, string name, Color color)
    {
        var rect = NewRect(parent, name);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    /// <summary>
    ///     Shows <paramref name="entry" />, a <see cref="BareButton" /> of a list, as the selected one or not: a lighter
    ///     background and a bar in <see cref="SelectedColor" /> on its left edge, outside its layout.
    /// </summary>
    internal static void MarkEntry(Button entry, bool selected)
    {
        (selected ? ButtonStyle.SelectedEntry : ButtonStyle.Entry).Apply(entry);
        var accent = (RectTransform?)entry.transform.Find(AccentName);
        if (accent == null)
        {
            if (!selected)
                return;
            accent = Fill(entry.transform, AccentName, SelectedColor);
            Layout(accent).ignoreLayout = true;
            accent.anchorMax = new Vector2(0f, 1f);
            accent.sizeDelta = new Vector2(AccentWidth, 0f);
            accent.pivot = new Vector2(0f, 0.5f);
        }

        accent.gameObject.SetActive(selected);
    }

    // A part of a bar between two of its fractions, widened by width.
    private static void BarPart(RectTransform bar, string name, float from, float to, float width, float height, Color color)
    {
        var part = Fill(bar, name, color);
        part.anchorMin = new Vector2(from, 0.5f);
        part.anchorMax = new Vector2(to, 0.5f);
        part.sizeDelta = new Vector2(width, height);
    }

    // A new, stretched rect: filling a plain parent, or laid out by a parent's layout group.
    private static RectTransform NewRect(Transform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        Stretch(rect);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // Keeps the height of the copied part in a layout group.
    private static void FixHeight(GameObject copy, GameObject template)
    {
        var layout = Layout(copy);
        if (layout.preferredHeight <= 0f)
            layout.preferredHeight = ((RectTransform)template.transform).rect.height;
        if (layout.minHeight <= 0f)
            layout.minHeight = layout.preferredHeight;
    }

    private static LayoutElement Layout(GameObject gameObject)
    {
        var layout = gameObject.GetComponent<LayoutElement>();
        return layout != null ? layout : gameObject.AddComponent<LayoutElement>();
    }
}
