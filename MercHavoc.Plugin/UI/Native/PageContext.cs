using System;
using MercHavoc.Core.Outfits;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>What a tab page builds with: its root container, the running outfit's company and a way to run actions.</summary>
internal sealed class PageContext
{
    private readonly Action<Action> _run;
    private readonly Action _rebuild;
    private readonly Action _scrollToTop;

    internal PageContext(RectTransform root, Company company, bool entered, Action<Action> run, Action rebuild, Action scrollToTop)
    {
        Root = root;
        Company = company;
        Entered = entered;
        _run = run;
        _rebuild = rebuild;
        _scrollToTop = scrollToTop;
    }

    /// <summary>
    ///     The empty container the page builds into: it fills the tab inside the window frame, under the line where
    ///     refusals show, and is laid out, so its rect gives the page's size. It has no layout group; start with
    ///     <see cref="NativeWidgets.Column" /> or <see cref="NativeWidgets.Row" />, which fill it.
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

    /// <summary>
    ///     Starts the page's scroll lists at the top on the next build, for an action that shows other content (a filter,
    ///     a sub-page); otherwise a rebuild leaves each list where it was.
    /// </summary>
    public void ScrollToTop() => _scrollToTop();
}
