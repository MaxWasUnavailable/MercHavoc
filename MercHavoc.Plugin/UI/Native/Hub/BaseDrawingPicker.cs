using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Bases;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The drawing of the outfit's base (<see cref="BaseArt" />) with what is fitted in its sections, each a button in its
///     drawn shape: white, and the selected one amber over a faint amber fill. The pointer lights the shape as it does a list's
///     entry. The parts without upgrades are grey, but for the white hold.
/// </summary>
internal static class BaseDrawingPicker
{
    private const float ClickOpacity = 0.5f;

    private static readonly Color HullColor = new(0.55f, 0.55f, 0.6f);
    private static readonly HashSet<string> HullLayers = ["legs", "hull", BaseDrawing.Patches];

    // A tenth opaque under the 15% of ButtonStyle.SelectedEntry.
    private static readonly Color SelectedFill = NativeWidgets.SelectedColor with { a = 2f / 3f };

    /// <summary>
    ///     Adds the drawing to <paramref name="parent" /> on <paramref name="page" />, whose height it leaves
    ///     <paramref name="below" /> units of, with the section <paramref name="selected" /> marked; pressing one runs
    ///     <paramref name="select" /> with its id. Returns what moves the mark, or null, with nothing added, without a drawing.
    /// </summary>
    public static SelectionMarks<string>? Build(Transform parent, RectTransform page, float below, OutfitBase outfitBase, string selected, Action<string> select)
    {
        var layers = BaseArt.Of(outfitBase);
        if (layers.Count == 0)
            return null;

        var picture = BaseDrawingBox.Create(parent, BaseArt.Drawing!, page, below).Picture;
        var marks = new Dictionary<string, Action<bool>>();
        foreach (var layer in layers)
        {
            var section = outfitBase.Sections.FirstOrDefault(section => section.Id == layer.Layer);
            if (section == null)
                Place(Lines(picture, layer, HullLayers.Contains(layer.Layer) ? HullColor : Color.white).rectTransform, layer.Area);
            else
                marks[section.Id] = Section(picture, layer, section.Label, () => select(section.Id));
        }

        Mark(selected, true);
        return new SelectionMarks<string>(selected, Mark);

        // A section without a picture has nothing to mark.
        void Mark(string id, bool marked)
        {
            if (marks.TryGetValue(id, out var mark))
                mark(marked);
        }
    }

    // A section's button, as large as what is seen of it and pressed within its mask; returns what marks it as the selected one or not.
    private static Action<bool> Section(RectTransform picture, BaseArt.LayerSprites layer, string label, Action onClick)
    {
        Image fill = null!, lines = null!;
        var button = NativeWidgets.BareButton(picture, label, onClick, (button, text) =>
        {
            text.gameObject.SetActive(false);
            fill = (Image)button.targetGraphic;
            fill.sprite = layer.Mask;
            fill.type = Image.Type.Simple;
            fill.alphaHitTestMinimumThreshold = ClickOpacity;
            lines = Lines(button.transform, layer, Color.white);
            Mark(button, false);
        });
        button.name = $"MercHavoc.BaseSection {layer.Layer}";
        Place((RectTransform)button.transform, layer.Area);
        return marked => Mark(button, marked);

        void Mark(Button control, bool marked)
        {
            fill.color = marked ? SelectedFill : Color.white;
            lines.color = marked ? NativeWidgets.SelectedColor : Color.white;
            (marked ? ButtonStyle.SelectedEntry : ButtonStyle.Entry).Apply(control);
        }
    }

    private static Image Lines(Transform parent, BaseArt.LayerSprites layer, Color color)
    {
        var lines = NativeWidgets.Fill(parent, $"MercHavoc.Lines {layer.Layer}", color).GetComponent<Image>();
        lines.sprite = layer.Lines;
        return lines;
    }

    // On the part of the picture that area is of the drawing's canvas.
    private static void Place(RectTransform rect, RectInt area)
    {
        var canvas = new Vector2(BaseArt.Drawing!.Width, BaseArt.Drawing.Height);
        rect.anchorMin = area.min / canvas;
        rect.anchorMax = area.max / canvas;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
