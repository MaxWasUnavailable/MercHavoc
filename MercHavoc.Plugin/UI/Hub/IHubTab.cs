namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     A tab of the outfit hub. Any concrete class with a parameterless constructor in the plugin assembly is
///     registered at startup (see <see cref="HubTabs" />); a class marked with a <c>[Feature]</c> that the self-check
///     disabled is left out. Tabs are only drawn while the outfit is running.
/// </summary>
internal interface IHubTab
{
    /// <summary>The tab's label, unique among the tabs.</summary>
    string Title { get; }

    /// <summary>Where the tab sits in the tab row, lowest first; ties are ordered by title.</summary>
    int Order { get; }

    /// <summary>Draws the tab's content with GUILayout inside the hub's scrolling content area.</summary>
    void Draw(HubContext context);
}
