namespace MercHavoc.Core.Contracts;

/// <summary>
///     When the HUD's panels not yet found are looked up, at a refresh (once a second): at each of the first
///     <see cref="Window" /> refreshes after a scene loads, then at every <see cref="Every" />th, so a panel shown late is
///     still found and a scene without one costs few searches.
/// </summary>
public sealed class PanelLookups
{
    /// <summary>The refreshes after a scene load at each of which the panels are looked up.</summary>
    public const int Window = 10;

    /// <summary>After the window, the panels are looked up at every this many refreshes.</summary>
    public const int Every = 10;

    private int _scene = -1;
    private int _refreshes;

    /// <summary>Whether the panels are looked up at this refresh, <paramref name="sceneLoads" /> scenes having loaded.</summary>
    public bool Due(int sceneLoads)
    {
        if (_scene != sceneLoads)
        {
            _scene = sceneLoads;
            _refreshes = 0;
        }

        var refresh = _refreshes++;
        return refresh < Window || refresh % Every == 0;
    }
}
