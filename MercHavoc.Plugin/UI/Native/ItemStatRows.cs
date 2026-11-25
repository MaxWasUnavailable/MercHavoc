using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>The stat rows <see cref="NativeWidgets.ItemProperties" /> builds, which another item's stats can fill again.</summary>
internal sealed class ItemStatRows : MonoBehaviour
{
    private ItemInformationPanel _stats = null!;
    private ItemPropertiesList _extras = null!;

    public void Initialize(ItemInformationPanel stats, ItemPropertiesList extras)
    {
        _stats = stats;
        _extras = extras;
    }

    /// <summary>Fills the rows with <paramref name="item" />'s stats and extra properties.</summary>
    public void Show(ItemData item)
    {
        _stats.SetItemData(item);
        var rows = _stats.GetComponentInChildren<ContentSizeFitter>();
        if (rows != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)rows.transform);
            NativeWidgets.Layout(_stats).preferredHeight = ((RectTransform)rows.transform).rect.height;
        }

        // The list destroys its rows at the end of the frame only, and they would be laid out until then.
        var extras = _extras.transform;
        for (var i = extras.childCount - 1; i >= 0; i--)
            DestroyImmediate(extras.GetChild(i).gameObject);
        _extras.BuildList(item);
    }
}
