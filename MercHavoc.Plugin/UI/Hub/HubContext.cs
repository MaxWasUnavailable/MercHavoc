using System;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>What a hub tab draws with: the running outfit's company, the shared styles, and a way to run actions.</summary>
internal sealed class HubContext
{
    private readonly Action<Action> _run;

    internal HubContext(Company company, MenuStyle style, Action<Action> run, bool entered)
    {
        Company = company;
        Style = style;
        _run = run;
        Entered = entered;
    }

    /// <summary>The running outfit's company.</summary>
    public Company Company { get; }

    public MenuStyle Style { get; }

    /// <summary>True on the tab's first draw since it was selected or the hub opened, so it can drop what an earlier visit showed.</summary>
    public bool Entered { get; }

    /// <summary>
    ///     Runs <paramref name="action" /> once the hub has finished drawing, so it can change what the hub shows without
    ///     breaking the frame's layout. An <see cref="InvalidOperationException" /> is shown to the player as its
    ///     message; anything else is logged and reported as a failure.
    /// </summary>
    public void Run(Action action) => _run(action);
}
