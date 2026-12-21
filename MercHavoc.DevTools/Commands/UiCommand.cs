using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.DevTools.Commands;

internal sealed class UiCommand : ICommand
{
    public string Name => "ui";

    private const int DefaultTreeDepth = 3;

    private static readonly List<GameObject> Hovered = [];

    public string Usage => "list [text] | click <index> | click <label> [n] | type <text> | slide <index> <value> | hover <index> | hover <label> [n] | hover /<path> | leave | deselect | escape | back | graphics [text] | fonts | " +
                           "tree <path> [depth] | scroll [<index> <position>]";

    public string Description =>
        "Lists the active, interactable UI buttons, toggles, dropdowns, sliders and text fields in hierarchy order (index, path, label; toggles marked [on] or [off], sliders with their value, text fields with their text, the event system's selection marked [selected]), " +
        "optionally those whose line contains <text>, or clicks one: by its index, or the nth (default 0) whose label equals <label>, " +
        "or starts with it if none equals it (ignoring case); a button through its onClick event, a toggle by switching it on, a dropdown by opening its list, whose entries are toggles, a text field by focusing it. " +
        "'type' types <text> into the focused text field, key by key. 'slide' moves the slider at <index> to <value>, as keys move it. " +
        "'hover' picks one the same way, or the first active object whose path ends with /<path>, and sends it and its parents pointer enter, as the pointer moving onto it would; 'leave' sends them pointer exit. 'deselect' clears the event system's selection, as a click on empty space does. 'escape' and 'back' call what the Escape and Back inputs call on the scene's panel navigation (closes the first open panel, else 'escape' toggles the escape menu). 'graphics' lists the active texts and images instead (path, screen rect, " +
        "text with its font and size, or sprite; [localized] when a localisation component sets it), optionally those " +
        "whose line contains <text>; 'fonts' lists the loaded TextMeshPro fonts (atlas population mode, source font) and Unity fonts; " +
        "'tree' writes the hierarchy under every object whose path ('<scene>:<root>/.../<name>') ends with <path> to dumps/ui-tree.txt: " +
        $"inactive objects marked (off), screen rects and components, down to <depth> levels (default {DefaultTreeDepth}); " +
        "'scroll' lists the active scroll views with their vertical position (1 at the top), or sets the one at <index>.";

    public string Execute(IReadOnlyList<string> args)
    {
        var controls = Controls();
        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "")
        {
            case "list":
                var text = string.Join(" ", args.Skip(1));
                var lines = controls
                    .Select((control, index) => $"{index} | {Describe(control)}")
                    .Where(line => line.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
                return lines.Count == 0 ? "No controls" : string.Join("\n", lines);
            case "graphics":
                var filter = string.Join(" ", args.Skip(1));
                var graphics = Graphics()
                    .Where(line => line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
                return graphics.Count == 0 ? "No texts or images" : string.Join("\n", graphics);
            case "fonts":
                return string.Join("\n", Fonts());
            case "deselect":
                var events = EventSystem.current;
                if (events == null || events.currentSelectedGameObject == null)
                    return "Nothing selected";
                var selected = events.currentSelectedGameObject;
                events.SetSelectedGameObject(null);
                return $"Deselected {Path(selected.transform)}";
            case "escape":
            case "back":
                var navigation = Object.FindAnyObjectByType<PanelNavigation>();
                if (navigation == null)
                    throw new CommandException("The scene has no panel navigation");
                navigation.ClosePanel(args[0].ToLowerInvariant() == "escape");
                return $"Sent {args[0].ToLowerInvariant()} to the panel navigation";
            case "click":
                var target = Target(controls, "click", args.Skip(1).ToList());
                if (target is Button button)
                    button.onClick.Invoke();
                else if (target is Toggle toggle)
                    toggle.isOn = true;
                else if (target is TMP_Dropdown dropdown)
                    dropdown.Show();
                else if (target is TMP_InputField field)
                    field.ActivateInputField();
                return $"Clicked {Describe(target)}";
            case "type":
                return Type(string.Join(" ", args.Skip(1)));
            case "slide":
                if (args.Count != 3 || !float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                    Target(controls, "slide", [args[1]]) is not Slider slider)
                    throw new CommandException($"Usage: {Name} slide <index of a slider> <value>");
                slider.value = value;
                return $"Moved {Describe(slider)}";
            case "hover":
                var hovered = args.Count > 1 && args[1].StartsWith('/')
                    ? UiObject(string.Join(" ", args.Skip(1)))
                    : Target(controls, "hover", args.Skip(1).ToList()).transform;
                Hover((RectTransform)hovered);
                return $"Hovering {Path(hovered)}";
            case "leave":
                var left = Hovered.Count;
                Leave();
                return left == 0 ? "Nothing hovered" : "Left the hovered control";
            case "tree":
                return Tree(args);
            case "scroll":
                return Scroll(args);
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    // A control by its index, or by its label with an optional index among the controls with matching labels.
    private Selectable Target(IReadOnlyList<Selectable> controls, string verb, List<string> args)
    {
        if (args.Count == 1 && int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            return index < controls.Count ? controls[index] : throw new CommandException($"Usage: {Name} {verb} <0..{controls.Count - 1}>");

        var n = 0;
        if (args.Count > 1 && int.TryParse(args[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var nth))
        {
            n = nth;
            args.RemoveAt(args.Count - 1);
        }

        if (args.Count == 0)
            throw new CommandException($"Usage: {Name} {verb} <index> | {verb} <label> [n]");
        var label = string.Join(" ", args);
        var matches = LabelMatch.Find(controls.Select(Label).ToList(), label);
        if (matches.Count == 0)
            throw new CommandException($"No active, interactable control '{label}'");
        if (n >= matches.Count)
            throw new CommandException($"Controls '{label}' have indices 0..{matches.Count - 1}");
        return controls[matches[n]];
    }

    // The keys the focused text field takes, as its own key events; the Input System's keys don't reach text fields.
    private static string Type(string text)
    {
        var field = Object.FindObjectsByType<TMP_InputField>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(f => f.isFocused);
        if (field == null)
            throw new CommandException("No text field is focused");
        foreach (var character in text)
            field.ProcessEvent(new Event { type = EventType.KeyDown, character = character });
        field.ForceLabelUpdate();
        return $"Typed '{text}'; the field holds '{field.text}'";
    }

    private static Transform UiObject(string path) =>
        Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(rect => Path(rect).EndsWith(path, StringComparison.Ordinal))
            .OrderBy(HierarchyKey, StringComparer.Ordinal)
            .FirstOrDefault() ?? throw new CommandException($"No active object's path ends with '{path}'");

    // Sends the object and each of its parents pointer enter, as the event system does when the pointer moves onto it
    // from outside the window, after pointer exit to what was hovered before.
    private static void Hover(RectTransform rect)
    {
        Leave();
        var data = new PointerEventData(EventSystem.current)
        {
            pointerEnter = rect.gameObject,
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
        };
        for (Transform target = rect; target != null; target = target.parent)
        {
            Hovered.Add(target.gameObject);
            ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerEnterHandler);
        }
    }

    // Sends pointer exit to what Hover entered.
    private static void Leave()
    {
        var data = new PointerEventData(EventSystem.current);
        foreach (var target in Hovered)
            if (target != null)
                ExecuteEvents.Execute(target, data, ExecuteEvents.pointerExitHandler);
        Hovered.Clear();
    }

    // Lists the active scroll views with their vertical position, or sets the nth one's.
    private string Scroll(IReadOnlyList<string> args)
    {
        var scrolls = Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(scroll => scroll.isActiveAndEnabled)
            .OrderBy(scroll => HierarchyKey(scroll.transform), StringComparer.Ordinal)
            .ToList();
        if (args.Count == 3 && int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < scrolls.Count &&
            float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var position))
            scrolls[index].verticalNormalizedPosition = Mathf.Clamp01(position);
        else if (args.Count != 1)
            throw new CommandException($"Usage: {Name} scroll [<index> <position 0..1, 1 at the top>]");

        return scrolls.Count == 0
            ? "No scroll views"
            : string.Join("\n", scrolls.Select((scroll, i) => $"{i} | {Path(scroll.transform)} | {scroll.verticalNormalizedPosition:0.###}"));
    }

    private string Tree(IReadOnlyList<string> args)
    {
        var words = args.Skip(1).ToList();
        var depth = DefaultTreeDepth;
        if (words.Count > 1 && int.TryParse(words[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var d))
        {
            depth = d;
            words.RemoveAt(words.Count - 1);
        }

        if (words.Count == 0)
            throw new CommandException($"Usage: {Name} tree <path> [depth]");
        var path = string.Join(" ", words);
        var roots = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.gameObject.scene.IsValid() && ScenePath(t).EndsWith(path, StringComparison.Ordinal))
            .OrderBy(t => HierarchyKey(t), StringComparer.Ordinal)
            .ToList();
        if (roots.Count == 0)
            throw new CommandException($"No object's path ends with '{path}'");

        var text = new StringBuilder();
        foreach (var root in roots)
        {
            text.AppendLine(ScenePath(root));
            Dump(root, 0, depth, text);
        }

        Directory.CreateDirectory(DevToolsPaths.DumpDirectory);
        var file = System.IO.Path.Combine(DevToolsPaths.DumpDirectory, "ui-tree.txt");
        File.WriteAllText(file, text.ToString());
        return $"Wrote the hierarchy under {roots.Count} object(s) to {file}";
    }

    private static void Dump(Transform transform, int level, int depth, StringBuilder text)
    {
        var components = transform.GetComponents<Component>()
            .Where(c => c != null && c is not Transform && c is not CanvasRenderer)
            .Select(c => c switch
            {
                TMP_Text label => $"TMP \"{Shorten(label.text)}\" {(label.font != null ? label.font.name : "-")} {label.fontSize:0.#} #{ColorUtility.ToHtmlStringRGBA(label.color)}",
                Image image => $"Image {(image.sprite != null ? image.sprite.name : "-")} #{ColorUtility.ToHtmlStringRGBA(image.color)}",
                CanvasGroup group => $"CanvasGroup alpha {group.alpha:0.##}",
                Graphic graphic => $"{graphic.GetType().Name} material {(graphic.material != null ? graphic.material.name : "-")}",
                _ => c.GetType().Name
            });
        var rect = transform is RectTransform rectTransform ? $" {ScreenRect(rectTransform)}" : "";
        if (transform.localPosition.z != 0f || transform.localScale != Vector3.one)
            rect += $" z {transform.localPosition.z:0.##} scale {transform.localScale}";
        var indent = new string(' ', level * 2);
        text.AppendLine($"{indent}{(transform.gameObject.activeSelf ? "" : "(off) ")}{transform.name}{rect} [{string.Join(", ", components)}]");
        if (level >= depth)
        {
            if (transform.childCount > 0)
                text.AppendLine($"{indent}  ... {transform.childCount} children");
            return;
        }

        foreach (Transform child in transform)
            Dump(child, level + 1, depth, text);
    }

    private static string Shorten(string? text)
    {
        var line = (text ?? "").Replace("\n", " ");
        return line.Length > 40 ? line.Substring(0, 40) + "..." : line;
    }

    private static string ScenePath(Transform transform) => $"{transform.gameObject.scene.name}:{Path(transform)}";

    private static List<Selectable> Controls() =>
        Object.FindObjectsByType<Selectable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(control => control is Button or Toggle or TMP_Dropdown or Slider or TMP_InputField && control.isActiveAndEnabled && control.IsInteractable())
            .OrderBy(control => HierarchyKey(control.transform), StringComparer.Ordinal)
            .ToList();

    private static IEnumerable<string> Graphics() =>
        Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(graphic => graphic.isActiveAndEnabled && graphic is TMP_Text or Image)
            .OrderBy(graphic => HierarchyKey(graphic.transform), StringComparer.Ordinal)
            .Select(graphic => $"{Path(graphic.transform)} | {ScreenRect(graphic.rectTransform)} | {Content(graphic)}" +
                               (Localized(graphic) ? " [localized]" : ""));

    private static IEnumerable<string> Fonts() =>
        Resources.FindObjectsOfTypeAll<TMP_FontAsset>()
            .Select(font => $"TMP {font.name} | {font.atlasPopulationMode} | source " +
                            (font.sourceFontFile != null ? font.sourceFontFile.name : "-"))
            .Concat(Resources.FindObjectsOfTypeAll<Font>()
                .Select(font => $"Font {font.name} | {(font.dynamic ? "dynamic" : "static")} | {string.Join(", ", font.fontNames ?? Array.Empty<string>())}"))
            .OrderBy(line => line, StringComparer.Ordinal);

    private static bool Localized(Graphic graphic) =>
        graphic.GetComponents<Component>()
            .Any(c => c != null && c.GetType().Namespace?.StartsWith("UnityEngine.Localization") == true);

    private static string Content(Graphic graphic) => graphic switch
    {
        TMP_Text text => $"\"{(text.text ?? "").Trim().Replace("\n", " ")}\" font {(text.font != null ? text.font.name : "-")} size {text.fontSize:0.#}",
        Image image => $"sprite {(image.sprite != null ? image.sprite.name : "-")}",
        _ => ""
    };

    private static string ScreenRect(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        var canvas = rect.GetComponentInParent<Canvas>();
        var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
        return $"({min.x:0},{min.y:0})-({max.x:0},{max.y:0})";
    }

    private static string Describe(Selectable control) =>
        $"{Path(control.transform)} | {Label(control)}{State(control)}{Selected(control)}";

    private static string Selected(Selectable control) =>
        EventSystem.current != null && EventSystem.current.currentSelectedGameObject == control.gameObject ? " [selected]" : "";

    private static string State(Selectable control) => control switch
    {
        Toggle toggle => toggle.isOn ? " [on]" : " [off]",
        Slider slider => $" [{slider.value.ToString(CultureInfo.InvariantCulture)}]",
        TMP_InputField field => $" [{field.text}]{(field.isFocused ? " [focused]" : "")}",
        _ => ""
    };

    // Sibling indices from the root down, zero-padded so ordinal order is hierarchy order.
    private static string HierarchyKey(Transform transform)
    {
        var indices = new List<string>();
        for (var current = transform; current != null; current = current.parent)
            indices.Add(current.GetSiblingIndex().ToString("D4"));
        indices.Reverse();
        return $"{transform.gameObject.scene.name}/{string.Join("/", indices)}";
    }

    private static string Path(Transform transform)
    {
        var names = new List<string>();
        for (var current = transform; current != null; current = current.parent)
            names.Add(current.name);
        names.Reverse();
        return string.Join("/", names);
    }

    private static string Label(Selectable control)
    {
        var tmp = control.GetComponentInChildren<TMP_Text>();
        if (tmp != null && !string.IsNullOrWhiteSpace(tmp.text))
            return tmp.text.Trim().Replace("\n", " ");
        var text = control.GetComponentInChildren<Text>();
        return text != null ? text.text.Trim().Replace("\n", " ") : "";
    }
}
