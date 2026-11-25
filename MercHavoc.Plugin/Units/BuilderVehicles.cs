using System;
using System.Collections.Generic;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI.Native;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Hides the vehicle builder's column of vehicles (<see cref="VehicleItemListBuilder" />): the builder refits one unit.
///     The builder's other columns are centred, and the one that takes its place gets the left edge the vehicles' frame
///     gave it.
/// </summary>
[Feature(UnitBay.FeatureName)]
internal static class BuilderVehicles
{
    private const float EdgeWidth = 4f;
    private static readonly List<Action> Restore = [];

    /// <summary>Hides the vehicles in the builder's <paramref name="content" />.</summary>
    public static void Hide(GameObject content, ILogger logger)
    {
        var lists = content.GetComponentsInChildren<VehicleItemListBuilder>();
        foreach (var list in lists)
        {
            list.gameObject.SetActive(false);
            Restore.Add(() =>
            {
                if (list != null)
                    list.gameObject.SetActive(true);
            });
            var columns = list.transform.parent.GetComponent<HorizontalLayoutGroup>();
            if (columns == null)
                continue;
            var alignment = columns.childAlignment;
            columns.childAlignment = Centred(alignment);
            Restore.Add(() =>
            {
                if (columns != null)
                    columns.childAlignment = alignment;
            });
        }

        if (lists.Length > 0)
            foreach (var preview in content.GetComponentsInChildren<VehicleBuilderPreview>())
                AddEdge(preview);
        else if (Restore.Count == 0)
            logger.Warn("Found no vehicle list in the vehicle builder; it stays as it is");
    }

    /// <summary>Shows what <see cref="Hide" /> hid, with the builder's own layout.</summary>
    public static void Show()
    {
        foreach (var restore in Restore)
            restore();
        Restore.Clear();
    }

    // Beside the vehicle window and the header over it.
    private static void AddEdge(VehicleBuilderPreview preview)
    {
        var window = preview.transform.Find("Content/Vehicle");
        var header = preview.transform.Find("Header") as RectTransform;
        if (window == null || header == null)
            return;
        var edge = (RectTransform)new GameObject("MercHavoc.Edge", typeof(RectTransform), typeof(Image)).transform;
        edge.gameObject.layer = window.gameObject.layer;
        edge.SetParent(window, false);
        edge.anchorMin = Vector2.zero;
        edge.anchorMax = new Vector2(0f, 1f);
        edge.offsetMin = new Vector2(-EdgeWidth, 0f);
        edge.offsetMax = new Vector2(0f, header.rect.height);
        edge.GetComponent<Image>().raycastTarget = false;
        NativeWidgets.Layout(edge).ignoreLayout = true;
        Restore.Add(() =>
        {
            if (edge != null)
                Object.Destroy(edge.gameObject);
        });
    }

    private static TextAnchor Centred(TextAnchor alignment) => alignment switch
    {
        TextAnchor.UpperLeft or TextAnchor.UpperRight => TextAnchor.UpperCenter,
        TextAnchor.MiddleLeft or TextAnchor.MiddleRight => TextAnchor.MiddleCenter,
        TextAnchor.LowerLeft or TextAnchor.LowerRight => TextAnchor.LowerCenter,
        _ => alignment
    };
}
