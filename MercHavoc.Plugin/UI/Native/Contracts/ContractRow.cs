using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     A contract row of the region popup: shows its contract while it is hovered or selected by gamepad navigation, and
///     grows to fit its label, as the game's mission buttons do.
/// </summary>
internal sealed class ContractRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    private const float Padding = 10f;

    private TMP_Text _label = null!;
    private LayoutElement _layout = null!;
    private float _minHeight;

    /// <summary>The row's contract id.</summary>
    public string ContractId { get; private set; } = "";

    /// <summary>Sets up the row for <paramref name="contractId" />, at least <paramref name="minHeight" /> high.</summary>
    public void Initialize(string contractId, TMP_Text label, LayoutElement layout, float minHeight)
    {
        ContractId = contractId;
        _label = label;
        _layout = layout;
        _minHeight = minHeight;
    }

    public void OnPointerEnter(PointerEventData eventData) => ContractPopup.Hover(ContractId);

    public void OnPointerExit(PointerEventData eventData) => ContractPopup.Unhover();

    public void OnSelect(BaseEventData eventData) => ContractPopup.Hover(ContractId);

    public void OnDeselect(BaseEventData eventData) => ContractPopup.Unhover();

    private void LateUpdate()
    {
        if (_label == null || _layout == null)
            return;

        var height = Mathf.Max(_minHeight, Mathf.Ceil(_label.preferredHeight + Padding));
        if (Mathf.Approximately(height, _layout.preferredHeight))
            return;

        _layout.preferredHeight = _layout.minHeight = height;
        var rect = (RectTransform)transform;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
    }
}
