using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using TMPro;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>The key at the top left of the strategic map: each holder's emblem and name with the number of its sectors, and the contested ones.</summary>
internal static class SectorKey
{
    private const string Contested = "Contested";
    private const float RowHeight = 31.5f;
    private const float ChipSide = 25.5f;
    private const float TextLeft = 36f;
    private const float Width = 160f;
    private const float FontSize = 16f;

    // Narrow enough for both colours to show in the chip.
    private const float StripeScale = 0.5f;

    private static readonly Vector2 Place = new(16f, 16f);
    private static readonly Color CountColour = new(0.62f, 0.62f, 0.62f);

    /// <summary>Adds the key of <paramref name="world" />'s sectors in their <paramref name="states" /> to <paramref name="parent" />.</summary>
    public static GameObject Create(Transform parent, World world, IReadOnlyDictionary<string, SectorState> states)
    {
        var key = new GameObject("MercHavoc.SectorKey", typeof(RectTransform)).GetComponent<RectTransform>();
        key.SetParent(parent, false);
        HolderLook.Place(key, Place, new Vector2(Width, 0f));

        var tally = SectorTally.Of(world, states);
        var row = 0;
        foreach (var (holder, sectors) in tally.Held)
        {
            HolderLook.Chip(key, holder, new Vector2(0f, row * RowHeight), ChipSide);
            Row(key, row++, holder.Label, sectors);
        }

        if (states.Values.FirstOrDefault(s => s.Contest != null) is { Contest: { } contest } contested)
        {
            var chip = NativeWidgets.Fill(key, "MercHavoc.Contested", Color.clear);
            HolderLook.Place(chip, new Vector2(0f, row * RowHeight), new Vector2(ChipSide, ChipSide));
            OutlinedArea square = new([new MapPoint(0, 0), new MapPoint(ChipSide, 0), new MapPoint(ChipSide, ChipSide), new MapPoint(0, ChipSide)]);
            AreaFill.Create(chip, "MercHavoc.Stripes", [square], StripeScale).Show(HolderLook.Colour(contested.Holder.Stripe), HolderLook.Colour(contest.By.Stripe));
            Row(key, row, Contested, tally.Contested);
        }

        return key.gameObject;
    }

    private static void Row(Transform key, int row, string name, int sectors)
    {
        Text(key, row, name, Color.white, TextAlignmentOptions.Left);
        Text(key, row, sectors.ToString(), CountColour, TextAlignmentOptions.Right);
    }

    private static void Text(Transform key, int row, string value, Color colour, TextAlignmentOptions alignment)
    {
        var text = NativeWidgets.Label(key, value, colour);
        text.fontSize = FontSize;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        HolderLook.Place(text.rectTransform, new Vector2(TextLeft, row * RowHeight), new Vector2(Width - TextLeft, ChipSide));
    }
}
