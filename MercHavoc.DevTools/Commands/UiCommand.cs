using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.DevTools.Commands;

internal sealed class UiCommand : ICommand
{
    public string Name => "ui";

    public string Usage => "list [text] | click <index> | escape | back | graphics [text] | fonts";

    public string Description =>
        "Lists the active, interactable UI buttons and toggles in hierarchy order (index, path, label; toggles marked [on] or [off]), " +
        "optionally those whose line contains <text>, or clicks the one with that index: a button through its onClick event, " +
        "a toggle by switching it on. 'escape' and 'back' call what the Escape and Back inputs call on the scene's panel navigation (closes the first open panel, else 'escape' toggles the escape menu). 'graphics' lists the active texts and images instead (path, screen rect, " +
        "text with its font and size, or sprite; [localized] when a localisation component sets it), optionally those " +
        "whose line contains <text>; 'fonts' lists the loaded TextMeshPro fonts (atlas population mode, source font) and Unity fonts.";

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
                return lines.Count == 0 ? "No buttons or toggles" : string.Join("\n", lines);
            case "graphics":
                var filter = string.Join(" ", args.Skip(1));
                var graphics = Graphics()
                    .Where(line => line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
                return graphics.Count == 0 ? "No texts or images" : string.Join("\n", graphics);
            case "fonts":
                return string.Join("\n", Fonts());
            case "escape":
            case "back":
                var navigation = Object.FindAnyObjectByType<PanelNavigation>();
                if (navigation == null)
                    throw new CommandException("The scene has no panel navigation");
                navigation.ClosePanel(args[0].ToLowerInvariant() == "escape");
                return $"Sent {args[0].ToLowerInvariant()} to the panel navigation";
            case "click":
                if (args.Count < 2 || !int.TryParse(args[1], out var index) || index < 0 || index >= controls.Count)
                    throw new CommandException($"Usage: {Name} click <0..{controls.Count - 1}>");
                var target = controls[index];
                if (target is Button button)
                    button.onClick.Invoke();
                else if (target is Toggle toggle)
                    toggle.isOn = true;
                return $"Clicked {Describe(target)}";
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static List<Selectable> Controls() =>
        Object.FindObjectsByType<Selectable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(control => control is Button or Toggle && control.isActiveAndEnabled && control.interactable)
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
        $"{Path(control.transform)} | {Label(control)}{(control is Toggle toggle ? toggle.isOn ? " [on]" : " [off]" : "")}";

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
