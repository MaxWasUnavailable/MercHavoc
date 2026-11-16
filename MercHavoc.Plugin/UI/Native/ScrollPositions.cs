using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Where the scroll lists under a root were scrolled, by order in the hierarchy, to put each list of a rebuilt root
///     back where the one in its place was; the scroll view clamps it once the list is laid out.
/// </summary>
internal sealed class ScrollPositions
{
    private readonly List<float> _offsets = [];

    /// <summary>Remembers the scroll lists under <paramref name="root" />.</summary>
    public void Save(Transform root)
    {
        _offsets.Clear();
        foreach (var scroll in root.GetComponentsInChildren<ScrollRect>())
            _offsets.Add(scroll.content != null ? scroll.content.anchoredPosition.y : 0f);
    }

    /// <summary>Forgets the remembered lists, so the next restore leaves the lists at the top.</summary>
    public void Clear() => _offsets.Clear();

    /// <summary>Puts the scroll lists under <paramref name="root" /> back where the remembered ones were.</summary>
    public void Restore(Transform root)
    {
        var scrolls = root.GetComponentsInChildren<ScrollRect>();
        for (var i = 0; i < scrolls.Length && i < _offsets.Count; i++)
            if (scrolls[i].content != null)
                scrolls[i].content.anchoredPosition = new Vector2(scrolls[i].content.anchoredPosition.x, _offsets[i]);
    }
}
