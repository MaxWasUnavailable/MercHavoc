using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Common.Gui;

/// <summary>
///     Widgets copied from the parts of the game's options panel (<see cref="SettingsPanel" />), which the title screen, the
///     main game menu and every mission have. All texts are shown as they are, without rich text tags. A plugin that uses
///     the kit declares the game members it reads on its own feature: <c>SettingsPanel._resolutionDropdown</c>,
///     <c>SettingsPanel._volumeSliderMaster</c> and <c>ButtonDataSetter._toggleInteractable</c>.
/// </summary>
public sealed class OptionsParts : IDisposable
{
    /// <summary>The height of a line of widgets.</summary>
    public const float LineHeight = 30f;

    /// <summary>The height of a row of tabs.</summary>
    public const float TabsHeight = 56f;

    private const float FontSize = 18f;
    private const float TabFontSize = 22f;
    private const float DetailSize = 15f;
    private const float MaxListHeight = 12f * LineHeight;
    private const float TextMargin = 10f;
    private const float ScrollbarGap = 6f;

    /// <summary>The colour of secondary text.</summary>
    public static readonly Color MutedColor = new(0.7f, 0.7f, 0.7f);

    /// <summary>The colour of a problem.</summary>
    public static readonly Color ProblemColor = new(1f, 0.45f, 0.4f);

    /// <summary>The colour of a problem on a light button.</summary>
    public static readonly Color EntryProblemColor = new(0.6f, 0.05f, 0.05f);

    /// <summary>The fill of what is selected and of a primary button.</summary>
    public static readonly Color SelectedColor = new(0.96f, 0.64f, 0.13f);

    private static readonly Color EntryDetailColor = new(0.3f, 0.3f, 0.3f);
    private static readonly Color SelectionColor = new(0f, 0f, 0f, 0.3f);

    private readonly IReadOnlyDictionary<string, GameObject> _templates;
    private readonly Dictionary<string, GameObject> _prepared = new();

    public OptionsParts(Canvas canvas)
    {
        var templates = Templates(canvas);
        if (templates.FirstOrDefault(template => template.Value == null).Key is { } missing)
            throw new InvalidOperationException($"The options panel has no {missing}.");
        _templates = templates.ToDictionary(template => template.Key, template => template.Value!);
    }

    /// <summary>The name of a part the options panel under <paramref name="canvas" /> doesn't have, or null if it has all.</summary>
    public static string? Missing(Canvas canvas) => Templates(canvas).FirstOrDefault(template => template.Value == null).Key;

    /// <summary>Destroys the parts prepared for copying.</summary>
    public void Dispose()
    {
        foreach (var part in _prepared.Values.Where(part => part != null))
            Object.Destroy(part);
        _prepared.Clear();
    }

    /// <summary>A container that stacks its children, each as wide as it is.</summary>
    public static RectTransform Column(Transform parent, float spacing)
    {
        var rect = Rect(parent, "MercHavoc.Column");
        Configure(rect.gameObject.AddComponent<VerticalLayoutGroup>(), spacing);
        return rect;
    }

    /// <summary>A container that places its children side by side, at their preferred widths and what is flexible.</summary>
    public static RectTransform Row(Transform parent, float spacing)
    {
        var rect = Rect(parent, "MercHavoc.Row");
        var group = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        Configure(group, spacing);
        group.childForceExpandWidth = false;
        return rect;
    }

    /// <summary>A space of <paramref name="width" /> and a line's height in a row, whose children fill it.</summary>
    public static RectTransform Slot(Transform parent, float width)
    {
        var slot = Rect(parent, "MercHavoc.Slot");
        Size(slot, width, LineHeight);
        return slot;
    }

    /// <summary>The layout element of <paramref name="widget" />, added if it has none.</summary>
    public static LayoutElement Layout(Component widget)
    {
        var layout = widget.GetComponent<LayoutElement>();
        return layout != null ? layout : widget.gameObject.AddComponent<LayoutElement>();
    }

    /// <summary>Fixes the size of <paramref name="widget" /> in a container; its width only if it isn't 0.</summary>
    public static void Size(Component widget, float width, float height)
    {
        var layout = Layout(widget);
        if (width > 0f)
            layout.minWidth = layout.preferredWidth = width;
        layout.minHeight = layout.preferredHeight = height;
        layout.flexibleWidth = 0f;
    }

    /// <summary>Makes <paramref name="widget" /> take the width its row leaves.</summary>
    public static void Widen(Component widget)
    {
        var layout = Layout(widget);
        layout.minWidth = layout.preferredWidth = 0f;
        layout.flexibleWidth = 1f;
    }

    /// <summary>The options window: its background, border and title bar.</summary>
    public RectTransform Window(Transform parent)
    {
        var copy = Copy("window", parent, prune: part =>
        {
            for (var i = part.transform.childCount - 1; i >= 0; i--)
                if (part.transform.GetChild(i).GetComponent<Image>() == null)
                    Object.DestroyImmediate(part.transform.GetChild(i).gameObject);
        });
        var rect = (RectTransform)copy.transform;
        Stretch(rect);
        return rect;
    }

    /// <summary>A wrapping text.</summary>
    public TMP_Text Text(Transform parent, string text, float size = FontSize, Color? color = null)
    {
        var label = Copy("text", parent, part => Plain(part.GetComponent<TMP_Text>(), TextAlignmentOptions.TopLeft)).GetComponent<TMP_Text>();
        label.text = text;
        label.fontSize = size;
        label.textWrappingMode = TextWrappingModes.Normal;
        if (color is { } c)
            label.color = c;
        return label;
    }

    /// <summary>A section's title, underlined.</summary>
    public void Section(Transform parent, string title)
    {
        var copy = Copy("section title", parent, part => Plain(part.GetComponentInChildren<TMP_Text>(true), null));
        Size(copy.transform, 0f, LineHeight);
        copy.GetComponentInChildren<TMP_Text>(true).text = title;
    }

    /// <summary>A button that runs <paramref name="onClick" />.</summary>
    public Button Button(Transform parent, string label, Action onClick)
    {
        var copy = Copy("button", parent, part =>
        {
            var text = part.GetComponentInChildren<TMP_Text>(true);
            Plain(text, null);
            text.fontSize = FontSize;
        });
        Stretch((RectTransform)copy.transform);
        copy.GetComponentInChildren<TMP_Text>(true).text = label;
        var button = copy.GetComponent<Button>();
        button.onClick.AddListener(() => onClick());
        return button;
    }

    /// <summary>A button of a list, its label at the left, filled while it is <paramref name="selected" />.</summary>
    public Button Entry(Transform parent, string label, Action onClick, bool selected)
    {
        var button = Button(parent, label, onClick);
        Size(button, 0f, LineHeight + 6f);
        var text = button.GetComponentInChildren<TMP_Text>(true);
        text.alignment = TextAlignmentOptions.Left;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.margin = new Vector4(TextMargin, 0f, TextMargin, 0f);
        if (selected)
            MarkEntry(button, true);
        return button;
    }

    /// <summary>Fills <paramref name="entry" />, a button of a list, as the selected one, or returns it to its own fill.</summary>
    public void MarkEntry(Button entry, bool selected)
    {
        entry.transition = selected ? Selectable.Transition.None : Selectable.Transition.ColorTint;
        entry.targetGraphic.color = selected ? SelectedColor : _prepared["button"].GetComponent<Button>().targetGraphic.color;
        if (selected)
            entry.targetGraphic.CrossFadeColor(Color.white, 0f, true, true);
    }

    /// <summary>
    ///     A list button of two lines, <paramref name="label" /> over a smaller <paramref name="detail" /> in its
    ///     <paramref name="tone" /> (a muted dark grey by default), filled while it is <paramref name="selected" />.
    /// </summary>
    public Button Entry(Transform parent, string label, string detail, Action onClick, bool selected, Color? tone = null)
    {
        var button = Entry(parent, label, onClick, selected);
        Size(button, 0f, 2f * LineHeight);
        var name = button.GetComponentInChildren<TMP_Text>(true);
        var line = Object.Instantiate(name.gameObject, name.transform.parent, false).GetComponent<TMP_Text>();
        line.name = "MercHavoc.Detail";
        line.text = detail;
        line.fontSize = DetailSize;
        line.color = tone ?? EntryDetailColor;
        Half(name.rectTransform, true);
        Half(line.rectTransform, false);
        name.alignment = TextAlignmentOptions.BottomLeft;
        line.alignment = TextAlignmentOptions.TopLeft;
        return button;
    }

    /// <summary>
    ///     Lets the keyboard and the gamepad's stick move between the buttons, toggles, sliders and dropdowns under
    ///     <paramref name="root" /> by their places on the screen; the copied parts take no navigation of their own. Text
    ///     fields keep none, so typed letters stay in them.
    /// </summary>
    public static void Navigable(Transform root)
    {
        foreach (var control in root.GetComponentsInChildren<Selectable>(true).Where(control => control is not TMP_InputField))
            control.navigation = new Navigation { mode = Navigation.Mode.Automatic };
    }

    /// <summary>Fills <paramref name="button" /> as the primary action of its row; its hover and press tints stay.</summary>
    public static Button Primary(Button button)
    {
        button.targetGraphic.color = SelectedColor;
        return button;
    }

    /// <summary>A check box at the left of <paramref name="slot" />.</summary>
    public Toggle Check(Transform slot, bool on, Action<bool> onChange)
    {
        var copy = Copy("check box", slot);
        var rect = (RectTransform)copy.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        var toggle = copy.GetComponent<Toggle>();
        toggle.SetIsOnWithoutNotify(on);
        toggle.onValueChanged.AddListener(value => onChange(value));
        return toggle;
    }

    /// <summary>A slider filling its slot but for <paramref name="room" /> at the right.</summary>
    public Slider Slider(Transform slot, float room)
    {
        var copy = Copy("slider", slot);
        var rect = (RectTransform)copy.transform;
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.offsetMin = new Vector2(0f, -10f);
        rect.offsetMax = new Vector2(-room, 10f);
        return copy.GetComponent<Slider>();
    }

    /// <summary>
    ///     A slider over the whole steps 0 to <paramref name="steps" />, at <paramref name="step" />, filling its slot but for
    ///     <paramref name="room" /> at the right, where its step shows as <paramref name="show" /> words it.
    ///     <paramref name="onMoved" /> runs with the step once the pointer lets go of the slider, or at the end of a frame the
    ///     keys or the gamepad moved it.
    /// </summary>
    public NumberSlider NumberSlider(Transform slot, float room, int steps, int step, Func<int, string> show, Action<int> onMoved)
    {
        var slider = Slider(slot, room + TextMargin);
        slider.minValue = 0f;
        slider.maxValue = steps;
        slider.wholeNumbers = true;
        var part = Slot(slot, 0f);
        part.anchorMin = new Vector2(1f, 0f);
        part.offsetMin = new Vector2(-room, 0f);
        var value = Text(part, "");
        value.alignment = TextAlignmentOptions.MidlineLeft;
        value.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(value.rectTransform);
        var number = new NumberSlider(slider, value, show) { Step = step };
        var moves = slider.gameObject.AddComponent<SliderMoves>();
        moves.Moved = () => onMoved(number.Step);
        slider.onValueChanged.AddListener(moved =>
        {
            number.Show((int)moved);
            moves.Mark();
        });
        return number;
    }

    /// <summary>
    ///     A row of tabs, the options panel's page toggles, labelled <paramref name="labels" />, each as wide as the others:
    ///     the one at <paramref name="selected" /> is on, and choosing another turns it on and runs
    ///     <paramref name="onSelect" /> with its index.
    /// </summary>
    public IReadOnlyList<Toggle> Tabs(Transform parent, IReadOnlyList<string> labels, int selected, Action<int> onSelect)
    {
        var copy = Copy("tabs", parent, prune: PrepareTabs);
        Size(copy.transform, 0f, TabsHeight);
        var row = copy.GetComponentInChildren<HorizontalLayoutGroup>(true).transform;
        var template = row.GetChild(0).gameObject;
        var tabs = new List<Toggle>();
        for (var i = 0; i < labels.Count; i++)
        {
            var tab = i == 0 ? template : Object.Instantiate(template, row, false);
            tab.name = $"MercHavoc.Tab {labels[i]}";
            tab.GetComponentInChildren<TMP_Text>(true).text = labels[i];
            var toggle = tab.GetComponent<Toggle>();
            toggle.SetIsOnWithoutNotify(i == selected);
            tabs.Add(toggle);
        }

        var current = selected;
        foreach (var (toggle, index) in tabs.Select((toggle, index) => (toggle, index)))
            toggle.onValueChanged.AddListener(on =>
            {
                if (!on)
                {
                    // The tab on stays on: it is left only by choosing another.
                    if (index == current)
                        toggle.SetIsOnWithoutNotify(true);
                    return;
                }

                if (index == current)
                    return;
                current = index;
                foreach (var other in tabs.Where(other => other != toggle))
                    other.SetIsOnWithoutNotify(false);
                onSelect(index);
            });
        return tabs;
    }

    /// <summary>A dropdown of <paramref name="options" /> filling its slot; picking another runs <paramref name="onSelect" />.</summary>
    public TMP_Dropdown Dropdown(Transform slot, IReadOnlyList<string> options, int selected, Action<int> onSelect)
    {
        var copy = Copy("dropdown", slot, PrepareDropdown);
        Stretch((RectTransform)copy.transform);
        var dropdown = copy.GetComponent<TMP_Dropdown>();
        dropdown.ClearOptions();
        dropdown.AddOptions(options.ToList());
        dropdown.SetValueWithoutNotify(selected);
        dropdown.RefreshShownValue();
        dropdown.template.sizeDelta = new Vector2(dropdown.template.sizeDelta.x, Mathf.Min(options.Count * LineHeight, MaxListHeight));
        dropdown.onValueChanged.AddListener(index => onSelect(index));
        return dropdown;
    }

    /// <summary>
    ///     A text field, the dropdown's box, filling its slot. Escape gives it back the text it had; leaving it any other way
    ///     runs <paramref name="onDone" /> with its text.
    /// </summary>
    public TMP_InputField Field(Transform slot, string text, string placeholder, Action<string> onDone)
    {
        var copy = Copy("field", slot, PrepareField, template: "dropdown");
        Stretch((RectTransform)copy.transform);
        var field = copy.GetComponent<TMP_InputField>();
        ((TMP_Text)field.placeholder).text = placeholder;
        field.SetTextWithoutNotify(text);
        field.onSubmit.AddListener(_ => Leave(field));
        field.onEndEdit.AddListener(value => onDone(value));
        return field;
    }

    /// <summary>Gives <paramref name="field" /> back the text it had, as its own Escape does, and takes the focus off it.</summary>
    public static void Cancel(TMP_InputField field)
    {
        field.ProcessEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape });
        Leave(field);
    }

    /// <summary>Takes the focus off <paramref name="field" />. Left selected, it would take the focus back on the next Enter.</summary>
    private static void Leave(TMP_InputField field)
    {
        field.DeactivateInputField();
        var events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject == field.gameObject)
            events.SetSelectedGameObject(null);
    }

    /// <summary>A scroll view filling the space its container leaves; returns the content to add widgets to.</summary>
    public RectTransform ScrollList(Transform parent, float spacing)
    {
        // The fit goes on after the copy is stripped of the game's scripts, which would take it too.
        var copy = Copy("scroll list", parent, list => ScrollListFit.Attach(list.GetComponent<ScrollRect>()), PrepareScrollList);
        Stretch((RectTransform)copy.transform);
        var layout = Layout(copy.transform);
        layout.flexibleWidth = layout.flexibleHeight = 1f;
        var content = copy.GetComponent<ScrollRect>().content;
        content.GetComponent<VerticalLayoutGroup>().spacing = spacing;
        return content;
    }

    /// <summary>
    ///     Scrolls the scroll list <paramref name="item" /> is in just far enough to show all of it; the canvases are laid
    ///     out first, so it works right after a rebuild.
    /// </summary>
    public static void Reveal(RectTransform item)
    {
        var scroll = item.GetComponentInParent<ScrollRect>();
        if (scroll == null || scroll.content == null)
            return;
        Canvas.ForceUpdateCanvases();
        var content = scroll.content;
        var view = (scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform).rect.height;
        var overflow = content.rect.height - view;
        if (overflow <= 0f)
            return;

        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(content, item);
        var top = content.rect.yMax - bounds.max.y;
        var bottom = content.rect.yMax - bounds.min.y;
        var offset = (1f - scroll.verticalNormalizedPosition) * overflow;
        if (top < offset)
            offset = top;
        else if (bottom > offset + view)
            offset = bottom - view;
        scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(offset / overflow);
    }

    private static Dictionary<string, GameObject?> Templates(Canvas canvas)
    {
        var settings = canvas.GetComponentInChildren<SettingsPanel>(true);
        var dropdown = settings == null ? null : settings._resolutionDropdown;
        var toggle = settings == null ? null : settings.GetComponentInChildren<SettingToggleItem>(true);
        var credits = Named<RectTransform>(settings, "Credits");
        var toggles = Named<RectTransform>(settings, "ToggleButtons");
        return new Dictionary<string, GameObject?>
        {
            ["window"] = ObjectOf(Named<RectTransform>(settings, "ContentWindow")),
            ["text"] = ObjectOf(dropdown == null ? null : dropdown.transform.parent.parent.GetComponentInChildren<TMP_Text>(true)),
            ["section title"] = ObjectOf(Named<RectTransform>(settings, "SubHeader_Display")),
            ["button"] = ObjectOf(Named<Button>(settings, "CloseButton")),
            ["check box"] = ObjectOf(toggle == null ? null : toggle.GetComponentInChildren<Toggle>(true)),
            ["slider"] = ObjectOf(settings == null ? null : settings._volumeSliderMaster),
            ["dropdown"] = ObjectOf(dropdown),
            ["scroll list"] = ObjectOf(credits == null ? null : credits.GetComponentInChildren<ScrollRect>(true)),
            ["tabs"] = ObjectOf(toggles == null ? null : toggles.parent)
        };
    }

    private static T? Named<T>(Component? root, string name) where T : Component =>
        root == null ? null : root.GetComponentsInChildren<T>(true).FirstOrDefault(part => part.name == name);

    private static GameObject? ObjectOf(Component? component) => component == null ? null : component.gameObject;

    // A copy of a part that is made once: pruned, stripped of game behaviour, then shaped.
    private GameObject Copy(string part, Transform parent, Action<GameObject>? shape = null, Action<GameObject>? prune = null, string? template = null)
    {
        if (!_prepared.TryGetValue(part, out var prepared))
        {
            prepared = NativeClone.Stage(_templates[template ?? part], $"MercHavoc.{part}");
            prune?.Invoke(prepared);
            NativeClone.Strip(prepared);
            shape?.Invoke(prepared);
            _prepared[part] = prepared;
        }

        var copy = NativeClone.Stage(prepared, prepared.name);
        NativeClone.Place(copy, parent);
        return copy;
    }

    private static void Plain(TMP_Text text, TextAlignmentOptions? alignment)
    {
        text.richText = false;
        text.parseCtrlCharacters = false;
        text.enableAutoSizing = false;
        text.raycastTarget = false;
        text.margin = Vector4.zero;
        if (alignment is { } a)
            text.alignment = a;
    }

    private static void PrepareDropdown(GameObject copy)
    {
        var dropdown = copy.GetComponent<TMP_Dropdown>();
        Plain(dropdown.captionText, null);
        Plain(dropdown.itemText, null);
        dropdown.captionText.fontSize = dropdown.itemText.fontSize = FontSize;
        // An ellipsised line that is taller than its rect isn't drawn, so the caption has the box's whole height.
        var caption = dropdown.captionText.rectTransform;
        caption.offsetMin = new Vector2(caption.offsetMin.x, 0f);
        caption.offsetMax = new Vector2(caption.offsetMax.x, 0f);
        dropdown.captionText.textWrappingMode = TextWrappingModes.NoWrap;
        dropdown.captionText.overflowMode = TextOverflowModes.Ellipsis;
        var item = dropdown.template.GetComponentInChildren<Toggle>(true);
        var itemRect = (RectTransform)item.transform;
        itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, LineHeight);
        var content = (RectTransform)itemRect.parent;
        content.sizeDelta = new Vector2(content.sizeDelta.x, LineHeight);
        // The chosen item stays clickable, so picking it again closes the list.
        foreach (var setter in item.GetComponents<ButtonDataSetter>())
            setter._toggleInteractable = false;
    }

    // The dropdown's box without its arrow and list, with a text field in place of the dropdown.
    private static void PrepareField(GameObject copy)
    {
        var dropdown = copy.GetComponent<TMP_Dropdown>();
        var text = dropdown.captionText;
        var box = dropdown.targetGraphic;
        Object.DestroyImmediate(dropdown);
        for (var i = copy.transform.childCount - 1; i >= 0; i--)
            if (copy.transform.GetChild(i) != text.transform)
                Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);

        var area = Rect(copy.transform, "Text Area");
        area.gameObject.AddComponent<RectMask2D>();
        area.offsetMin = new Vector2(TextMargin, 2f);
        area.offsetMax = new Vector2(-TextMargin, -2f);
        Plain(text, TextAlignmentOptions.Left);
        text.fontSize = FontSize;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.text = "";
        text.transform.SetParent(area, false);
        Stretch(text.rectTransform);
        var placeholder = Object.Instantiate(text.gameObject, area, false).GetComponent<TMP_Text>();
        placeholder.name = "Placeholder";
        placeholder.alpha = 0.75f;
        placeholder.transform.SetAsFirstSibling();

        var field = copy.AddComponent<TMP_InputField>();
        field.textViewport = area;
        field.textComponent = text;
        field.placeholder = placeholder;
        field.targetGraphic = box;
        field.pointSize = FontSize;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.richText = false;
        field.onFocusSelectAll = true;
        field.restoreOriginalTextOnEscape = true;
        field.customCaretColor = true;
        field.caretColor = text.color;
        field.caretWidth = 2;
        field.selectionColor = SelectionColor;
        // Typed letters that are also navigation keys must not move the selection off the field.
        field.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    // The tab bar with its first toggle only, which takes as much of the bar's width as each other tab.
    private static void PrepareTabs(GameObject copy)
    {
        var row = copy.GetComponentInChildren<HorizontalLayoutGroup>(true);
        for (var i = row.transform.childCount - 1; i > 0; i--)
            Object.DestroyImmediate(row.transform.GetChild(i).gameObject);
        row.childControlWidth = row.childForceExpandWidth = true;
        var tab = row.transform.GetChild(0);
        tab.gameObject.SetActive(true);
        var layout = Layout(tab);
        layout.minWidth = layout.preferredWidth = 0f;
        layout.flexibleWidth = 1f;
        var text = tab.GetComponentInChildren<TMP_Text>(true);
        Plain(text, TextAlignmentOptions.Center);
        text.fontSize = TabFontSize;
    }

    // The scroll view with an empty content that stacks its widgets, and its vertical bar only.
    private static void PrepareScrollList(GameObject copy)
    {
        var scroll = copy.GetComponent<ScrollRect>();
        var viewport = scroll.viewport;
        for (var i = viewport.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(viewport.GetChild(i).gameObject);
        scroll.horizontal = false;
        if (scroll.horizontalScrollbar != null)
            Object.DestroyImmediate(scroll.horizontalScrollbar.gameObject);
        scroll.horizontalScrollbar = null;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        scroll.verticalScrollbarSpacing = ScrollbarGap;
        if (scroll.verticalScrollbar != null)
        {
            var bar = (RectTransform)scroll.verticalScrollbar.transform;
            bar.sizeDelta = new Vector2(bar.sizeDelta.x, 0f);
            bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, 0f);
        }

        Stretch(viewport);
        // While the bar shows, the scroll view narrows the viewport about its pivot; pivoted at its top left, it gives up
        // the width on the bar's side only.
        viewport.pivot = new Vector2(0f, 1f);
        var content = Rect(viewport, "MercHavoc.ScrollContent");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        Configure(content.gameObject.AddComponent<VerticalLayoutGroup>(), 0f);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
    }

    private static void Configure(HorizontalOrVerticalLayoutGroup group, float spacing)
    {
        group.spacing = spacing;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;
        group.childAlignment = TextAnchor.UpperLeft;
    }

    private static RectTransform Rect(Transform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        Stretch(rect);
        return rect;
    }

    // The upper or lower half of a stretched rect, the halves meeting a little below its middle.
    private static void Half(RectTransform rect, bool upper)
    {
        Stretch(rect);
        const float split = 0.55f;
        rect.anchorMin = new Vector2(0f, upper ? split : 0f);
        rect.anchorMax = new Vector2(1f, upper ? 1f : split);
    }

    /// <summary>Spans <paramref name="rect" /> from <paramref name="min" /> to <paramref name="max" /> of its parent.</summary>
    public static void Span(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
