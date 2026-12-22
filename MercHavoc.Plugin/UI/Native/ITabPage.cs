using System.Collections.Generic;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The mod's content of a main game menu tab that has a mod root (<see cref="MenuTab.Hub" />,
///     <see cref="MenuTab.Bay" />). A class implementing it with a parameterless constructor anywhere in the plugin
///     assembly is registered at startup (<see cref="TabPages" />), one per tab; one marked with a <c>[Feature]</c> the
///     self-check disabled is left out. The page is built from scratch each time the tab is shown, after each action that
///     changes the company (<see cref="PageContext.Run" />) and on <see cref="PageContext.Rebuild" /> or
///     <see cref="MenuTabs.Refresh" />; one that only selects, filters or sorts changes it in place
///     (<see cref="PageContext.Change(System.Action)" />).
///     A page is one instance for the whole session, across outfits, so it drops what it held for a visit when
///     <see cref="PageContext.Entered" /> is true.
/// </summary>
internal interface ITabPage
{
    /// <summary>The tab the page fills.</summary>
    MenuTab Tab { get; }

    /// <summary>The names of the page's sub-pages, which <c>merc tab</c> and <see cref="MenuTabs.Select" /> accept; empty when it has none.</summary>
    IReadOnlyList<string> SubPages { get; }

    /// <summary>Makes the sub-page named <paramref name="name" /> (ignoring case) the one the next build shows; false when there is none.</summary>
    bool SelectSubPage(string name);

    /// <summary>Builds the page into <see cref="PageContext.Root" />, which is empty.</summary>
    void Build(PageContext context);
}
