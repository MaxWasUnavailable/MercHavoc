using System.Collections.Generic;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Worlds;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>Parts that show who holds a sector: colours, and an emblem on its holder's colour.</summary>
internal static class HolderLook
{
    // The share of a chip's side its emblem may take.
    private const float EmblemShare = 0.87f;

    private static readonly Dictionary<Emblem, Texture2D> Emblems = new();

    /// <summary>The colour <paramref name="hex" /> (<c>#RRGGBB</c>) with <paramref name="alpha" />.</summary>
    public static Color Colour(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString(hex, out var colour);
        colour.a = alpha;
        return colour;
    }

    /// <summary>Adds a square of <paramref name="side" /> units with <paramref name="holder" />'s emblem on its colour, its top-left corner at <paramref name="at" /> from the parent's.</summary>
    public static void Chip(Transform parent, Holder holder, Vector2 at, float side)
    {
        var chip = NativeWidgets.Fill(parent, $"MercHavoc.Holder {holder.Id}", Colour(holder.Stripe));
        Place(chip, at, new Vector2(side, side));
        var emblem = new GameObject("MercHavoc.Emblem", typeof(RectTransform)).AddComponent<RawImage>();
        emblem.transform.SetParent(chip, false);
        emblem.texture = TextureOf(holder.Emblem);
        emblem.raycastTarget = false;
        // Whole screen pixels for each of the emblem's, or they come out uneven.
        var scale = parent.GetComponentInParent<Canvas>(true).rootCanvas.scaleFactor;
        var pixels = Mathf.Max(1f, Mathf.Floor(side * EmblemShare * scale / Emblem.Size));
        emblem.rectTransform.sizeDelta = Vector2.one * (Emblem.Size * pixels / scale);
    }

    /// <summary>Puts <paramref name="rect" /> with its top-left corner <paramref name="at" /> from its parent's, x to the right and y down.</summary>
    public static void Place(RectTransform rect, Vector2 at, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(at.x, -at.y);
        rect.sizeDelta = size;
    }

    private static Texture2D TextureOf(Emblem emblem)
    {
        if (Emblems.TryGetValue(emblem, out var made) && made != null)
            return made;

        var texture = new Texture2D(Emblem.Size, Emblem.Size, TextureFormat.RGBA32, false)
        {
            name = "MercHavoc.Emblem", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        for (var y = 0; y < Emblem.Size; y++)
        for (var x = 0; x < Emblem.Size; x++)
            texture.SetPixel(x, Emblem.Size - 1 - y, emblem[x, y] ? Color.white : Color.clear);
        texture.Apply(false, true);
        return Emblems[emblem] = texture;
    }
}
