using MercHavoc.Core.Outfits;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     A sub-page of the Hub tab (<see cref="HubTabPage" />). A class implementing it with a parameterless constructor
///     anywhere in the plugin assembly is found at startup (<see cref="HubPages" />); one marked with a <c>[Feature]</c>
///     the self-check disabled is left out. A page is one instance for the whole session; it drops what it held for a
///     visit when <see cref="PageContext.Entered" /> is true, which it is on the first build since the tab or the
///     sub-page was shown.
/// </summary>
internal interface IHubPage
{
    /// <summary>The page's title in the side list and over the page, unique among the pages; <c>merc tab hub &lt;title&gt;</c> selects it.</summary>
    string Title { get; }

    /// <summary>Where the page sits in the side list, lowest first; the lowest is shown on arriving at the menu.</summary>
    int Order { get; }

    /// <summary>The line under the page's title in the side list, read on every build of the tab; null for none.</summary>
    StatusLine? Status(Company company);

    /// <summary>Builds the page's content, under its title, into <see cref="PageContext.Root" />, which is empty and has no layout group.</summary>
    void Build(PageContext context);
}
