using System;
using MercHavoc.Core.Outfits;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>What a tab page builds with: its root container, the running outfit's company and a way to run actions.</summary>
internal sealed class PageContext
{
    private readonly Action<Action> _run;
    private readonly Action _rebuild;

    internal PageContext(RectTransform root, Company company, bool entered, Action<Action> run, Action rebuild)
    {
        Root = root;
        Company = company;
        Entered = entered;
        _run = run;
        _rebuild = rebuild;
    }

    /// <summary>
    ///     The empty container the page builds into: it fills the tab inside the window frame, under the line where
    ///     refusals show. It has no layout group; start with <see cref="NativeWidgets.Column" /> or
    ///     <see cref="NativeWidgets.Row" />, which fill it.
    /// </summary>
    public RectTransform Root { get; }

    /// <summary>The running outfit's company.</summary>
    public Company Company { get; }

    /// <summary>True on the first build since the tab was shown, so the page can drop what an earlier visit showed.</summary>
    public bool Entered { get; }

    /// <summary>
    ///     Runs <paramref name="action" /> now, then rebuilds the page. An <see cref="InvalidOperationException" /> (a
    ///     refusal) shows its message over the page in the refusal colour until the next action or visit; anything else
    ///     is logged and shown as a failure.
    /// </summary>
    public void Run(Action action) => _run(action);

    /// <summary>Rebuilds the page at the end of the frame.</summary>
    public void Rebuild() => _rebuild();
}
