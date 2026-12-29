using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>Parts that show who holds a sector, hires or fights: colours, an emblem on its side's colour, and a front in segments.</summary>
internal static class HolderLook
{
    // The share of a chip's side its emblem may take.
    private const float EmblemShare = 0.87f;

    private const float SegmentGap = 2.25f;
    private const float WonAlpha = 0.45f;
    private const float WonFrame = 2f;

    // The stripes of a band, and how wide they are to the map's.
    private const float BandLength = 700f;
    private const float BandDepth = 20f;
    private const float BandScale = 0.5f;

    // Behind the emblem of a faction that holds no sectors.
    private static readonly Color Neutral = new(0.345f, 0.345f, 0.36f);

    private static readonly Dictionary<Emblem, Texture2D> Emblems = new();

    /// <summary>The colour <paramref name="hex" /> (<c>#RRGGBB</c>) with <paramref name="alpha" />.</summary>
    public static Color Colour(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString(hex, out var colour);
        colour.a = alpha;
        return colour;
    }

    /// <summary>Adds a square of <paramref name="side" /> units with <paramref name="holder" />'s emblem on its colour, its top-left corner at <paramref name="at" /> from the parent's.</summary>
    public static void Chip(Transform parent, Holder holder, Vector2 at, float side) => Chip(parent, holder.Id, Colour(holder.Stripe), holder.Emblem, at, new Vector2(side, side));

    /// <summary>As <see cref="Chip(Transform, Holder, Vector2, float)" /> for <paramref name="faction" />, on grey when it holds no sectors, and without an emblem when it has none.</summary>
    public static void Chip(Transform parent, Faction? faction, Vector2 at, float side) => Chip(parent, faction, at, new Vector2(side, side));

    /// <summary>As <see cref="Chip(Transform, Faction, Vector2, float)" />, its colour filling <paramref name="size" />.</summary>
    public static void Chip(Transform parent, Faction? faction, Vector2 at, Vector2 size) =>
        Chip(parent, faction?.Id ?? "none", ColourOf(faction), faction?.Emblem, at, size);

    /// <summary>Fills <paramref name="parent" /> with stripes in the colours of <paramref name="one" /> and <paramref name="other" />.</summary>
    public static void Stripes(RectTransform parent, Faction? one, Faction? other)
    {
        parent.gameObject.AddComponent<RectMask2D>();
        // Wider than any of its parents, which cut it off.
        var area = new OutlinedArea([new MapPoint(0, 0), new MapPoint(BandLength, 0), new MapPoint(BandLength, BandDepth), new MapPoint(0, BandDepth)]);
        AreaFill.Create(parent, "MercHavoc.Stripes", [area], BandScale).Show(ColourOf(one), ColourOf(other));
    }

    private static Color ColourOf(Faction? faction) => faction?.Stripe is { } stripe ? Colour(stripe) : Neutral;

    /// <summary>The faction with <paramref name="id" />, or null when the content has none.</summary>
    public static Faction? FactionOf(string id) => ContractRules.Content?.Factions.FirstOrDefault(f => f.Id == id);

    private static void Chip(Transform parent, string id, Color colour, Emblem? picture, Vector2 at, Vector2 size)
    {
        var chip = NativeWidgets.Fill(parent, $"MercHavoc.Emblem {id}", colour);
        Place(chip, at, size);
        if (picture == null)
            return;
        var emblem = new GameObject("MercHavoc.Emblem", typeof(RectTransform)).AddComponent<RawImage>();
        emblem.transform.SetParent(chip, false);
        emblem.texture = TextureOf(picture);
        emblem.raycastTarget = false;
        // Whole screen pixels for each of the emblem's, or they come out uneven.
        var scale = parent.GetComponentInParent<Canvas>(true).rootCanvas.scaleFactor;
        var pixels = Mathf.Max(1f, Mathf.Floor(Mathf.Min(size.x, size.y) * EmblemShare * scale / Emblem.Size));
        emblem.rectTransform.sizeDelta = Vector2.one * (Emblem.Size * pixels / scale);
    }

    /// <summary>
    ///     Adds the front of a contested sector to <paramref name="parent" />, its segments in both sides' colours, with its
    ///     top-left corner <paramref name="at" /> from the parent's. The segments <paramref name="won" /> would bring its side
    ///     are framed in amber.
    /// </summary>
    public static void Front(Transform parent, Holder holder, SectorContest contest, Vector2 at, Vector2 size, (Holder Side, int Segments)? won = null)
    {
        // Those won lie next to the front, on the other side's half.
        var (first, end) = won is not { } gain ? (0, 0)
            : gain.Side == holder ? (contest.Front, contest.Front + gain.Segments) : (contest.Front - gain.Segments, contest.Front);
        var step = (size.x + SegmentGap) / SectorContest.Segments;
        for (var i = 0; i < SectorContest.Segments; i++)
        {
            var isWon = i >= first && i < end;
            var segment = NativeWidgets.Fill(parent, "MercHavoc.Front", Colour((i < contest.Front ? holder : contest.By).Stripe, isWon ? WonAlpha : 1f));
            Place(segment, new Vector2(at.x + i * step, at.y), new Vector2(step - SegmentGap, size.y));
            if (isWon)
                _ = new EdgeFrame(segment, NativeWidgets.SelectedColor, WonFrame);
        }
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
