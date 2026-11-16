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

    public string Usage => "list [text] | click <index>";

    public string Description =>
        "Lists the active, interactable UI buttons and toggles in hierarchy order (index, path, label; toggles marked [on] or [off]), " +
        "optionally those whose line contains <text>, or clicks the one with that index: a button through its onClick event, " +
        "a toggle by switching it on.";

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
