using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The widget kit's input widgets: a dropdown copied from the game's display settings, and a search field and a
///     text area made of the same box, and a header and a name that can be edited in place; the dropdown and the search field
///     are the height of a <see cref="NativeWidgets.FilterButton" />. While a field is focused or a list is open, Escape and Back only leave it (<see cref="EscapeGuard" />).
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._toggleInteractable))]
internal static class NativeFields
{
    private const float ItemHeight = 30f;
    private const float MaxListHeight = 12f * ItemHeight;
    private const float TextMargin = 10f;
    private const float FontSize = 18f;
    private const float ClearSize = 26f;
    private const float PlaceholderAlpha = 0.75f;
    private const float ListGap = 2f;
    private const int MaxTextLength = 40;
    private const float MinAreaHeight = 120f;

    /// <summary>The share of its size a name shrinks to before it is cut off.</summary>
    public const float SmallestName = 0.6f;

    private static readonly Color SelectionColor = new(0f, 0f, 0f, 0.3f);

    private static NativeTemplates Templates =>
        NativeTemplates.Current ?? throw new InvalidOperationException("The native menu widgets are only available once the native menu tabs were installed.");

    /// <summary>Makes the stripped copies that dropdowns and search fields are copied from, which the first of each would otherwise make.</summary>
    public static void Prepare()
    {
        DropdownPrepared();
        SearchFieldPrepared();
    }

    private static GameObject DropdownPrepared() => NativeClone.Prepare<object?>(Templates.Dropdown, "dropdown", PrepareDropdown).Prepared;

    private static GameObject SearchFieldPrepared() =>
        NativeClone.Prepare<object?>(Templates.Dropdown, "search field", copy => PrepareTextField(copy, ClearSize, false)).Prepared;

    /// <summary>
    ///     A dropdown of <paramref name="options" /> showing the one at <paramref name="selected" />; picking another runs
    ///     <paramref name="onSelect" /> with its index. Its list draws over the menu and closes on a click beside it.
    /// </summary>
    public static TMP_Dropdown Dropdown(Transform parent, IReadOnlyList<string> options, int selected, Action<int> onSelect)
    {
        var copy = NativeClone.Stage(DropdownPrepared(), $"MercHavoc.Dropdown {options[0]}");
        var dropdown = copy.GetComponent<TMP_Dropdown>();
        dropdown.ClearOptions();
        dropdown.AddOptions(options.ToList());
        dropdown.SetValueWithoutNotify(selected);
        dropdown.RefreshShownValue();
        var list = dropdown.template;
        list.sizeDelta = new Vector2(list.sizeDelta.x, Mathf.Min(options.Count * ItemHeight, MaxListHeight));
        NativeClone.Place(copy, parent);
        dropdown.onValueChanged.AddListener(index => onSelect(index));
        EscapeGuard.Attach(dropdown, () => dropdown.IsExpanded, dropdown.Hide);
        return dropdown;
    }

    /// <summary>
    ///     A text field holding <paramref name="text" />, with <paramref name="placeholder" /> while it is empty and a button
    ///     that clears it while it isn't; each change of its text runs <paramref name="onChange" />.
    /// </summary>
    public static TMP_InputField SearchField(Transform parent, string placeholder, string text, Action<string> onChange)
    {
        var copy = NativeClone.Stage(SearchFieldPrepared(), $"MercHavoc.SearchField {placeholder}");
        var field = copy.GetComponent<TMP_InputField>();
        ((TMP_Text)field.placeholder).text = placeholder;
        field.SetTextWithoutNotify(text);
        NativeClone.Place(copy, parent);

        var clear = NativeWidgets.FilterButton(copy.transform, "X", () =>
        {
            field.text = "";
            field.ActivateInputField();
        });
        var rect = (RectTransform)clear.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-2f, 0f);
        rect.sizeDelta = new Vector2(ClearSize, ClearSize);
        clear.gameObject.SetActive(text.Length > 0);

        field.onValueChanged.AddListener(value =>
        {
            clear.gameObject.SetActive(value.Length > 0);
            onChange(value);
        });
        field.onSubmit.AddListener(_ => Leave(field));
        EscapeGuard.Attach(field, () => field.isFocused, () => Leave(field));
        return field;
    }

    /// <summary>
    ///     A text field of several lines that takes the height its container leaves, holding <paramref name="text" /> of at
    ///     most <paramref name="maxLength" /> characters, with <paramref name="placeholder" /> while it is empty; each change
    ///     of its text runs <paramref name="onChange" />. Enter starts a line.
    /// </summary>
    public static TMP_InputField TextArea(Transform parent, string placeholder, string text, int maxLength, Action<string> onChange)
    {
        var (prepared, _) = NativeClone.Prepare<object?>(Templates.Dropdown, "text area", copy => PrepareTextField(copy, 0f, true));
        var copy = NativeClone.Stage(prepared, "MercHavoc.TextArea");
        var field = copy.GetComponent<TMP_InputField>();
        ((TMP_Text)field.placeholder).text = placeholder;
        field.characterLimit = maxLength;
        field.SetTextWithoutNotify(text);
        NativeClone.Place(copy, parent);
        field.onValueChanged.AddListener(value => onChange(value));
        EscapeGuard.Attach(field, () => field.isFocused, () => Leave(field));
        return field;
    }

    /// <summary>
    ///     A <see cref="NativeWidgets.Header" /> titled <paramref name="title" /> that edits <paramref name="text" /> in place:
    ///     clicking the header turns it the selected filter's orange and shows the text, selected, in place of the title, of at most <paramref name="maxLength" />
    ///     characters, with <paramref name="placeholder" /> while it is empty. Enter or a click elsewhere runs
    ///     <paramref name="onSubmit" /> with it, a click elsewhere only when it differs from <paramref name="text" />; Escape, or
    ///     the field being disabled, shows the title again.
    /// </summary>
    public static TMP_InputField HeaderField(Transform parent, string title, string text, string placeholder, int maxLength, Action<string> onSubmit)
    {
        var shown = NativeWidgets.Header(parent, title);
        return EditInPlace(parent.GetChild(parent.childCount - 1).gameObject, shown, NativeWidgets.SelectedColor, text, placeholder, maxLength, onSubmit);
    }

    /// <summary>
    ///     A name in a page's own text, <paramref name="size" /> large and smaller where it doesn't fit, that edits
    ///     <paramref name="text" /> in place as a <see cref="HeaderField" /> does. It has no fill but a faint one under the
    ///     pointer and a faint orange one while it is edited.
    /// </summary>
    public static TMP_InputField NameField(Transform parent, string title, float size, string text, string placeholder, int maxLength, Action<string> onSubmit)
    {
        var line = new GameObject("MercHavoc.NameField", typeof(RectTransform)).transform;
        line.SetParent(parent, false);
        // The fill reaches past the name, whose first letter stays at the column's edge.
        var box = NativeWidgets.Fill(line, "MercHavoc.NameBox", Color.white);
        Stretch(box, new Vector2(-TextMargin, 0f), Vector2.zero);
        var area = (RectTransform)new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D)).transform;
        area.SetParent(box, false);
        Stretch(area, new Vector2(TextMargin, 0f), Vector2.zero);
        var shown = NativeWidgets.Label(area, title);
        shown.fontSize = size;
        shown.alignment = TextAlignmentOptions.Left;
        shown.textWrappingMode = TextWrappingModes.NoWrap;
        shown.overflowMode = TextOverflowModes.Overflow;
        Stretch(shown.rectTransform, Vector2.zero, Vector2.zero);
        var layout = NativeWidgets.Layout(line);
        layout.minHeight = layout.preferredHeight = Mathf.Ceil(shown.GetPreferredValues(title).y);
        layout.flexibleWidth = 1f;

        var field = EditInPlace(box.gameObject, shown, ButtonStyle.SelectedCard.Rest, text, placeholder, maxLength, onSubmit);
        field.selectionColor = ButtonStyle.SelectedCard.Lit;
        shown.overflowMode = TextOverflowModes.Ellipsis;
        shown.enableAutoSizing = true;
        shown.fontSizeMin = size * SmallestName;
        shown.fontSizeMax = size;
        var colors = field.colors;
        colors.normalColor = colors.disabledColor = ButtonStyle.Entry.Rest;
        colors.highlightedColor = colors.pressedColor = ButtonStyle.Entry.Lit;
        field.colors = colors;
        return field;
    }

    /// <summary>Starts editing <paramref name="field" />, as a click on it does.</summary>
    public static void Edit(TMP_InputField field)
    {
        field.Select();
        field.ActivateInputField();
    }

    // Makes the box that shows a title edit a text in its place, filled with a colour while it does.
    private static TMP_InputField EditInPlace(GameObject header, TMP_Text shown, Color editing, string text, string placeholder, int maxLength, Action<string> onSubmit)
    {
        var edited = Object.Instantiate(shown.gameObject, shown.transform.parent, false).GetComponent<TMP_Text>();
        edited.name = "Edited";
        edited.richText = false;
        edited.text = "";
        var hint = Object.Instantiate(edited.gameObject, shown.transform.parent, false).GetComponent<TMP_Text>();
        hint.name = "Placeholder";
        hint.text = placeholder;
        hint.alpha = 0f;

        header.SetActive(false);
        var field = header.AddComponent<TMP_InputField>();
        field.textViewport = (RectTransform)shown.transform.parent;
        field.textComponent = edited;
        field.placeholder = hint;
        field.targetGraphic = header.GetComponentInChildren<Graphic>(true);
        field.targetGraphic.raycastTarget = true;
        field.pointSize = shown.fontSize;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.characterLimit = maxLength;
        field.richText = false;
        field.onFocusSelectAll = true;
        field.restoreOriginalTextOnEscape = false;
        field.customCaretColor = true;
        field.caretColor = shown.color;
        field.caretWidth = 2;
        field.selectionColor = SelectionColor;
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = field.colors;
        colors.selectedColor = editing;
        field.colors = colors;
        header.SetActive(true);

        var submitted = false;
        var cancelled = false;
        field.onSelect.AddListener(_ =>
        {
            submitted = false;
            cancelled = false;
            shown.enabled = false;
            hint.alpha = PlaceholderAlpha;
            field.SetTextWithoutNotify(text);
        });
        field.onSubmit.AddListener(value =>
        {
            if (submitted)
                return;
            submitted = true;
            onSubmit(value);
        });
        field.onEndEdit.AddListener(value =>
        {
            if (submitted)
                return;
            var keep = !cancelled && !field.wasCanceled && field.isActiveAndEnabled && value != text;
            field.SetTextWithoutNotify("");
            hint.alpha = 0f;
            shown.enabled = true;
            Leave(field);
            if (!keep)
                return;
            submitted = true;
            onSubmit(value);
        });
        EscapeGuard.Attach(field, () => field.isFocused, () =>
        {
            cancelled = true;
            Leave(field);
        });
        return field;
    }

    // Left while still selected, a field takes the focus back on the next Escape or Enter.
    private static void Leave(TMP_InputField field)
    {
        field.DeactivateInputField();
        var events = EventSystem.current;
        if (events != null && events.currentSelectedGameObject == field.gameObject)
            events.SetSelectedGameObject(null);
    }

    private static object? PrepareDropdown(GameObject copy)
    {
        NativeClone.Strip(copy);
        FixHeight(copy);
        var dropdown = copy.GetComponent<TMP_Dropdown>();
        dropdown.captionText.fontSize = FontSize;
        dropdown.itemText.fontSize = FontSize;
        // The list opens a line under the box and fits its items.
        var item = dropdown.template.GetComponentInChildren<Toggle>(true);
        var itemRect = (RectTransform)item.transform;
        itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, ItemHeight);
        var content = (RectTransform)itemRect.parent;
        content.sizeDelta = new Vector2(content.sizeDelta.x, ItemHeight);
        dropdown.template.anchoredPosition = new Vector2(0f, -ListGap);
        // The chosen item stays clickable, so picking it again closes the list.
        foreach (var setter in item.GetComponents<ButtonDataSetter>())
            setter._toggleInteractable = false;
        return null;
    }

    // The dropdown's box without its arrow and list, with a text field in place of the dropdown, leaving room at the right.
    private static object? PrepareTextField(GameObject copy, float rightRoom, bool lines)
    {
        NativeClone.Strip(copy);
        if (lines)
            FillHeight(copy);
        else
            FixHeight(copy);
        var dropdown = copy.GetComponent<TMP_Dropdown>();
        var text = dropdown.captionText;
        var box = dropdown.targetGraphic;
        Object.DestroyImmediate(dropdown);
        for (var i = copy.transform.childCount - 1; i >= 0; i--)
            if (copy.transform.GetChild(i) != text.transform)
                Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);

        var area = (RectTransform)new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D)).transform;
        area.SetParent(copy.transform, false);
        var margin = lines ? TextMargin : 2f;
        Stretch(area, new Vector2(TextMargin, margin), new Vector2(-TextMargin - rightRoom, -margin));
        text.fontSize = FontSize;
        text.alignment = lines ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Left;
        text.textWrappingMode = lines ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.text = "";
        text.transform.SetParent(area, false);
        Stretch(text.rectTransform, Vector2.zero, Vector2.zero);
        var placeholder = Object.Instantiate(text.gameObject, area, false).GetComponent<TMP_Text>();
        placeholder.name = "Placeholder";
        placeholder.alpha = PlaceholderAlpha;
        placeholder.transform.SetAsFirstSibling();

        var field = copy.AddComponent<TMP_InputField>();
        field.textViewport = area;
        field.textComponent = text;
        field.placeholder = placeholder;
        field.targetGraphic = box;
        field.pointSize = FontSize;
        field.lineType = lines ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
        field.characterLimit = MaxTextLength;
        field.richText = false;
        field.onFocusSelectAll = false;
        field.restoreOriginalTextOnEscape = false;
        field.customCaretColor = true;
        field.caretColor = text.color;
        field.caretWidth = 2;
        field.selectionColor = SelectionColor;
        // Typed letters that are also navigation keys must not move the selection off the field.
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        return null;
    }

    private static void FixHeight(GameObject copy)
    {
        var layout = NativeWidgets.Layout(copy.transform);
        layout.minHeight = layout.preferredHeight = ((RectTransform)Templates.FilterButton.transform).rect.height;
    }

    private static void FillHeight(GameObject copy)
    {
        var layout = NativeWidgets.Layout(copy.transform);
        layout.minHeight = layout.preferredHeight = MinAreaHeight;
        layout.flexibleHeight = 1f;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = min;
        rect.offsetMax = max;
    }
}
