using System;
using MercHavoc.Common.Logging;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Runs the actions of the page a <see cref="TabRoot" /> or a <see cref="ModalScreen" /> shows, and holds what they
///     leave to it: the refusal on its refusal line and whether the page is due a rebuild.
/// </summary>
internal sealed class PageActions(ILogger logger, Action showRefusal)
{
    /// <summary>The message on the refusal line, or null.</summary>
    public string? Refusal { get; set; }

    /// <summary>True while the page waits for its rebuild.</summary>
    public bool Due { get; private set; } = true;

    /// <summary>Whether the next build starts the page's scroll lists at the top.</summary>
    public bool ToTop { get; private set; } = true;

    /// <summary>Asks for a rebuild.</summary>
    public void Rebuild() => Due = true;

    /// <summary>Starts the page's scroll lists at the top on the next build.</summary>
    public void ScrollToTop() => ToTop = true;

    /// <summary>Runs <paramref name="action" />, shows its refusal or clears the last one, and asks for a rebuild.</summary>
    public void Run(Action action)
    {
        Refuse(MenuAction.Run(action, logger));
        Rebuild();
    }

    /// <summary>
    ///     Runs <paramref name="action" />, shows its refusal or clears the last one, and unless it was refused shows what
    ///     it changed with <paramref name="show" />. An action that fails otherwise, or a <paramref name="show" /> that
    ///     throws, shows as a failure and asks for a rebuild.
    /// </summary>
    public void Change(Action action, Action show)
    {
        var refusal = MenuAction.Run(() =>
        {
            try
            {
                action();
            }
            catch (Exception e) when (e is not InvalidOperationException)
            {
                Rebuild();
                throw;
            }
        }, logger);
        Refuse(refusal);
        if (refusal == null && MenuAction.Run(show, logger) is { } failure)
        {
            Refuse(failure);
            Rebuild();
        }
    }

    /// <summary>Takes what was asked for, as the page is built.</summary>
    public void Built() => Due = ToTop = false;

    private void Refuse(string? message)
    {
        Refusal = message;
        showRefusal();
    }
}
