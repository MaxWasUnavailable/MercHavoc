using System;
using MercHavoc.Core.Outfits;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>What a tab page builds with: its root container, the running outfit's company and the ways to run actions.</summary>
internal sealed class PageContext
{
    private readonly PageActions _actions;

    internal PageContext(RectTransform root, Company company, bool entered, PageActions actions)
    {
        Root = root;
        Company = company;
        Entered = entered;
        _actions = actions;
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

    /// <summary>The context of a part of the page that is built on its own, in <paramref name="root" />.</summary>
    public PageContext For(RectTransform root, bool entered) => new(root, Company, entered, _actions);

    /// <summary>
    ///     Runs <paramref name="action" /> now, then rebuilds the page: for an action that changes the company, or one whose
    ///     effect on the page isn't known. An <see cref="InvalidOperationException" /> (a refusal) shows its message over
    ///     the page in the refusal colour until the next action or visit; anything else is logged and shown as a failure.
    /// </summary>
    public void Run(Action action) => _actions.Run(action);

    /// <summary>
    ///     Runs <paramref name="show" /> now, which selects, filters or sorts and changes only the widgets that show it; the
    ///     last refusal goes away. If it throws, the failure shows and the page is rebuilt.
    /// </summary>
    public void Change(Action show) => _actions.Change(() => { }, show);

    /// <summary>
    ///     Runs <paramref name="action" />, which can be refused as in <see cref="Run" />, then <paramref name="show" />, which
    ///     changes only the widgets that show its result. A refused action leaves the page as it is.
    /// </summary>
    public void Change(Action action, Action show) => _actions.Change(action, show);

    /// <summary>Rebuilds the page at the end of the frame.</summary>
    public void Rebuild() => _actions.Rebuild();

    /// <summary>
    ///     Starts the page's scroll lists at the top on the next build, for an action that shows other content; otherwise a
    ///     rebuild leaves each list where it was.
    /// </summary>
    public void ScrollToTop() => _actions.ScrollToTop();
}
