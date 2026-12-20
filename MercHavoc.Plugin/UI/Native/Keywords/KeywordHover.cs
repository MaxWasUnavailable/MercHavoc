using MercHavoc.Core.Items;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>
///     Shows a keyword's tooltip while the pointer is over the object (a row's name). It takes the UI's
///     pointer events, so the gamepad's virtual cursor opens it as the mouse does.
/// </summary>
internal sealed class KeywordHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private KeywordText _keyword = null!;

    /// <summary>Makes <paramref name="target" /> show <paramref name="keyword" />.</summary>
    public static void Attach(GameObject target, KeywordText keyword) => target.AddComponent<KeywordHover>()._keyword = keyword;

    public void OnPointerEnter(PointerEventData eventData) => KeywordTooltip.Show((RectTransform)transform, _keyword);

    public void OnPointerExit(PointerEventData eventData) => KeywordTooltip.HideFor(transform);

    private void OnDisable() => KeywordTooltip.HideFor(transform);
}
