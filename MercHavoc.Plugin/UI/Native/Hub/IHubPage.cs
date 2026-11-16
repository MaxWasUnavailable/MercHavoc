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
    /// <summary>The page's title in the sub-tab bar, unique among the pages; <c>merc tab hub &lt;title&gt;</c> selects it.</summary>
    string Title { get; }

    /// <summary>Where the page sits in the sub-tab bar, lowest first; the lowest is shown on arriving at the menu.</summary>
    int Order { get; }

    /// <summary>Builds the page into <see cref="PageContext.Root" />, which is empty and has no layout group.</summary>
    void Build(PageContext context);
}
