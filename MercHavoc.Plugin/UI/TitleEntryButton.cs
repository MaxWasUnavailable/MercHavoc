using System;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Adds the merc-mode entry to the title screen's button panel as a copy of the vanilla Options button, below it.
/// </summary>
[Feature(MercMode.FeatureName)]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._optionsButton))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._continueButton))]
internal static class TitleEntryButton
{
    private const string Label = "Mercenaries";

    /// <summary>Adds the entry button and returns it, or null if the title screen's button panel isn't there.</summary>
    public static Button? TryAdd(Action onClick)
    {
        var panel = Object.FindObjectsByType<OpeningScreenButtonPanel>(FindObjectsSortMode.None)
            .FirstOrDefault(p => p._optionsButton != null && p._continueButton != null);
        if (panel == null)
            return null;

        var template = panel._optionsButton.gameObject;

        // Cloned under an inactive holder so the copy's localisation components can be removed before they run;
        // otherwise they would overwrite the label with the localised "Options".
        var holder = new GameObject("MercHavoc.CloneHolder");
        holder.SetActive(false);
        var entry = Object.Instantiate(template, holder.transform);
        entry.name = "MercHavocButton";
        foreach (var component in entry.GetComponentsInChildren<Component>(true)
                     .Where(c => c != null && c.GetType().Namespace?.StartsWith("UnityEngine.Localization") == true))
            Object.DestroyImmediate(component);

        var text = entry.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            // The label is longer than the vanilla ones; let it shrink to fit inside the button's border.
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = text.fontSize / 2;
            text.margin = new Vector4(16, 0, 16, 0);
            text.enableAutoSizing = true;
            text.text = Label;
        }

        var button = entry.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => onClick());

        entry.transform.SetParent(template.transform.parent, false);
        entry.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
        Object.Destroy(holder);
        return button;
    }
}
