namespace MercHavoc.Core.Contracts;

/// <summary>Which of the HUD's panels not yet found are looked up at a refresh.</summary>
public enum PanelSearch
{
    /// <summary>None.</summary>
    None,

    /// <summary>Every panel not found.</summary>
    All,

    /// <summary>Only the panels looked up among shown objects, which can show up late.</summary>
    Shown
}

/// <summary>
///     When the HUD's panels not yet found are looked up, at a refresh (once a second): every one at each of the first
///     <see cref="Window" /> refreshes after a scene loads; after that, those looked up among shown objects at every
///     <see cref="Every" />th, since a panel found among hidden objects too is there from the start or not at all.
/// </summary>
public sealed class PanelLookups
{
    /// <summary>The refreshes after a scene load at each of which every panel not found is looked up.</summary>
    public const int Window = 10;

    /// <summary>After the window, the panels looked up among shown objects are looked up at every this many refreshes.</summary>
    public const int Every = 10;

    private int _scene = -1;
    private int _refreshes;

    /// <summary>Which panels are looked up at this refresh, <paramref name="sceneLoads" /> scenes having loaded.</summary>
    public PanelSearch Due(int sceneLoads)
    {
        if (_scene != sceneLoads)
        {
            _scene = sceneLoads;
            _refreshes = 0;
        }

        var refresh = _refreshes++;
        return refresh < Window ? PanelSearch.All : refresh % Every == 0 ? PanelSearch.Shown : PanelSearch.None;
    }
}
