using System;
using MercHavoc.Core.Items;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>
///     Shows a keyword's tooltip while the pointer is over the object (a keyword chip, a row's name). It takes the UI's
///     pointer events, so the gamepad's virtual cursor opens it as the mouse does.
/// </summary>
internal sealed class KeywordHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private KeywordText _keyword = null!;
    private Action<bool>? _highlight;
    private bool _below;

    /// <summary>Makes <paramref name="target" /> show <paramref name="keyword" />, calling <paramref name="highlight" /> as the pointer enters and leaves; <paramref name="below" /> opens the tooltip below it.</summary>
    public static void Attach(GameObject target, KeywordText keyword, Action<bool>? highlight = null, bool below = false)
    {
        var hover = target.AddComponent<KeywordHover>();
        hover._keyword = keyword;
        hover._highlight = highlight;
        hover._below = below;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _highlight?.Invoke(true);
        KeywordTooltip.ShowOver((RectTransform)transform, _keyword, _below);
    }

    public void OnPointerExit(PointerEventData eventData) => Leave();

    private void OnDisable() => Leave();

    private void Leave()
    {
        _highlight?.Invoke(false);
        KeywordTooltip.HideFor(transform);
    }
}
