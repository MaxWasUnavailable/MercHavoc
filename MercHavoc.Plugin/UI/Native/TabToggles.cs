using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>The main game menu's tabs.</summary>
internal enum MenuTab
{
    /// <summary>The Strategic Map tab, the contract board in merc mode.</summary>
    Map,

    /// <summary>The Tech Tree tab, the Hub in merc mode.</summary>
    Hub,

    /// <summary>The Engineering tab, the unit bay in merc mode.</summary>
    Bay
}

/// <summary>
///     The main game menu's tab toggles, recognised by what the panel each one shows holds: the map's region notes, the
///     engineering list, or the tech tree's research notes. A tab toggle belongs to a toggle group and shows its panel
///     through a persistent <c>onValueChanged</c> listener.
/// </summary>
internal sealed class TabToggles
{
    private readonly Dictionary<MenuTab, Toggle> _toggles;

    private TabToggles(Dictionary<MenuTab, Toggle> toggles) => _toggles = toggles;

    /// <summary>The tabs found.</summary>
    public IEnumerable<MenuTab> Tabs => _toggles.Keys;

    /// <summary>The toggle of <paramref name="tab" />, or null when it wasn't found.</summary>
    public Toggle? Toggle(MenuTab tab) => _toggles.TryGetValue(tab, out var toggle) ? toggle : null;

    /// <summary>The panel the toggle of <paramref name="tab" /> shows, or null when it wasn't found.</summary>
    public GameObject? Panel(MenuTab tab) => Toggle(tab) is { } toggle ? PanelOf(toggle) : null;

    /// <summary>The lowest object holding every tab toggle and panel found, or null when none was found.</summary>
    public Transform? Container()
    {
        var parts = _toggles.Values.Select(toggle => toggle.transform)
            .Concat(_toggles.Values.Select(PanelOf).Where(panel => panel != null).Select(panel => panel!.transform))
            .ToList();
        if (parts.Count == 0)
            return null;
        var container = parts[0].parent;
        while (container != null && !parts.All(part => part.IsChildOf(container)))
            container = container.parent;
        return container;
    }

    /// <summary>Finds the tab toggles among <paramref name="transforms" />.</summary>
    public static TabToggles Find(IEnumerable<Transform> transforms)
    {
        var toggles = new Dictionary<MenuTab, Toggle>();
        foreach (var toggle in transforms.Select(t => t.GetComponent<Toggle>()).Where(t => t != null && t.group != null))
        {
            var panel = PanelOf(toggle);
            if (panel != null && TabOf(panel) is { } tab && !toggles.ContainsKey(tab))
                toggles[tab] = toggle;
        }

        return new TabToggles(toggles);
    }

    private static MenuTab? TabOf(GameObject panel)
    {
        if (panel.GetComponentInChildren<WorkshopNodeListBuilder>(true) != null)
            return MenuTab.Bay;
        if (panel.GetComponentInChildren<UiResearchNoteHandler>(true) != null)
            return MenuTab.Hub;
        if (panel.GetComponentInChildren<LocationNote>(true) != null)
            return MenuTab.Map;
        return null;
    }

    private static GameObject? PanelOf(Toggle toggle)
    {
        var events = toggle.onValueChanged;
        for (var i = 0; i < events.GetPersistentEventCount(); i++)
        {
            var target = events.GetPersistentTarget(i) switch
            {
                GameObject go => go,
                Component component => component.gameObject,
                _ => null
            };
            if (target != null)
                return target;
        }

        return null;
    }
}
