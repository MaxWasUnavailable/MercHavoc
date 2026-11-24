using System;
using System.Collections.Generic;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's sub-tab bar: one button per title, left to right, the selected one marked. It knows only the titles
///     and the selection, so its look changes here alone.
/// </summary>
internal static class SubTabBar
{
    /// <summary>The width of a button of the bar.</summary>
    public const float ButtonWidth = 240f;

    /// <summary>
    ///     Adds the bar to <paramref name="parent" />: a button per entry of <paramref name="titles" />, the one at
    ///     <paramref name="selected" /> marked; pressing one calls <paramref name="select" /> with its index.
    /// </summary>
    public static RectTransform Build(Transform parent, IReadOnlyList<string> titles, int selected, Action<int> select)
    {
        var bar = NativeWidgets.Row(parent, expandWidth: false);
        bar.name = "MercHavoc.SubTabBar";
        for (var i = 0; i < titles.Count; i++)
        {
            var index = i;
            var button = NativeWidgets.FilterButton(bar, titles[i], () => select(index), i == selected);
            NativeWidgets.Layout(button).preferredWidth = ButtonWidth;
        }

        return bar;
    }
}
