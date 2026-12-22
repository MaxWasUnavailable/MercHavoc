using System;
using System.Collections.Generic;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Which entry of a page's list, row of filters or row of tabs is selected. Selecting another changes the mark of the
///     entry left and of the one reached, through <paramref name="mark" />, and of no other.
/// </summary>
internal sealed class SelectionMarks<T>(T selected, Action<T, bool> mark)
{
    private T _selected = selected;

    /// <summary>Moves the mark to <paramref name="entry" />; false if it is there already.</summary>
    public bool Select(T entry)
    {
        if (EqualityComparer<T>.Default.Equals(entry, _selected))
            return false;
        mark(_selected, false);
        _selected = entry;
        mark(entry, true);
        return true;
    }
}
