using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Items;
using MercHavoc.Damage.Core;
using UnityEngine;

namespace MercHavoc.Damage.Pictures;

/// <summary>
///     A debug panel over the screen for checking a chassis's masks: each of its pictures enlarged with the section areas
///     drawn over it, and beside it the picture tinted as a sample (hull damaged, the sections destroyed and healthy in
///     turn). Shown by the <c>section-masks</c> command.
/// </summary>
internal static class MaskOverlay
{
    private const float Margin = 40f;
    private const float PictureHeight = 300f;

    private static readonly Color[] AreaColors =
    [
        new(0f, 0.9f, 1f, 0.35f), new(1f, 0.2f, 0.9f, 0.35f), new(1f, 0.95f, 0.1f, 0.35f), new(0.3f, 0.4f, 1f, 0.35f)
    ];

    private static GUIStyle? _label;

    /// <summary>The chassis shown, or null while the panel is hidden.</summary>
    public static VehicleItemData? Shown { get; set; }

    /// <summary>Every loaded vehicle with an identifier, by name.</summary>
    public static List<VehicleItemData> Vehicles() =>
        ItemCopies.Loaded<VehicleItemData>()
            .Where(v => v != null && !string.IsNullOrEmpty(v.UnlockGuid))
            .GroupBy(v => v.UnlockGuid)
            .Select(g => g.First())
            .OrderBy(v => v.ItemName)
            .ThenBy(v => v.UnlockGuid)
            .ToList();

    /// <summary>How the masks of <paramref name="vehicle" /> fit its pictures, one line per picture.</summary>
    public static IEnumerable<string> Describe(VehicleItemData vehicle) =>
        Kinds(vehicle).Select(p =>
        {
            var mask = SectionPictures.Map.For(vehicle.UnlockGuid, p.Kind);
            var size = p.Picture == null ? "none" : $"{p.Picture.rect.width}x{p.Picture.rect.height}";
            var fit = mask == null ? "no mask" : SectionPictures.MaskFor(vehicle.UnlockGuid, p.Kind, p.Picture) == null
                ? $"mask for {mask.Width}x{mask.Height} doesn't fit"
                : $"mask fits, sections {(mask.Sections.Count == 0 ? "none" : string.Join(", ", mask.Sections.Select(s => s.Section)))}";
            return $"{p.Kind.ToString().ToLowerInvariant()}: picture {size}, {fit}";
        });

    /// <summary>The chassis's pictures by kind.</summary>
    public static IEnumerable<(PictureKind Kind, Sprite? Picture)> Kinds(ItemData vehicle) =>
        [(PictureKind.Tile, vehicle.Preview32), (PictureKind.Drawing, vehicle.PreviewOutline)];

    public static void Draw()
    {
        var vehicle = Shown;
        if (vehicle == null)
            return;

        _label ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = true };
        var panel = new Rect(Margin, Margin, Screen.width - Margin * 2, Screen.height - Margin * 2);
        Fill(panel, new Color(0.05f, 0.05f, 0.08f, 0.95f));
        GUI.Label(new Rect(panel.x + 12, panel.y + 8, panel.width - 24, 48),
            $"{vehicle.ItemName} ({vehicle.UnlockGuid})\n{string.Join("   ", Describe(vehicle))}", _label);

        var y = panel.y + 70;
        foreach (var (kind, picture) in Kinds(vehicle))
        {
            if (picture == null)
                continue;
            var mask = SectionPictures.Map.For(vehicle.UnlockGuid, kind);
            var scale = Mathf.Max(1, Mathf.Floor(Mathf.Min(PictureHeight / picture.rect.height, (panel.width / 2 - 40) / picture.rect.width)));
            var rect = new Rect(panel.x + 20, y, picture.rect.width * scale, picture.rect.height * scale);
            Fill(rect, new Color(0.12f, 0.12f, 0.16f, 1f));
            DrawSprite(rect, picture);
            if (mask != null)
                DrawAreas(rect, mask);

            var sample = mask == null ? null : SectionPictures.Tint(vehicle.UnlockGuid, kind, picture, Sample(mask), kind == PictureKind.Drawing);
            if (sample != null)
            {
                var tinted = new Rect(rect.xMax + 40, y, rect.width, rect.height);
                Fill(tinted, new Color(0.12f, 0.12f, 0.16f, 1f));
                DrawSprite(tinted, sample);
            }

            y += rect.height + 30;
        }
    }

    // Hull damaged, the sections destroyed and healthy in turn, so each shade shows.
    private static PictureShades Sample(PictureMask mask) =>
        new(DamageShade.Damaged, mask.Sections.Select((s, i) => (s.Section, i % 2 == 0 ? DamageShade.Destroyed : DamageShade.Healthy))
            .ToDictionary(p => p.Section, p => p.Item2));

    private static void DrawAreas(Rect rect, PictureMask mask)
    {
        for (var i = 0; i < mask.Sections.Count; i++)
        {
            var section = mask.Sections[i];
            var color = AreaColors[i % AreaColors.Length];
            foreach (var area in section.Areas)
            {
                var r = new Rect(rect.x + (float)area.Left * rect.width, rect.y + (float)area.Top * rect.height,
                    (float)(area.Right - area.Left) * rect.width, (float)(area.Bottom - area.Top) * rect.height);
                Fill(r, color);
                Outline(r, new Color(color.r, color.g, color.b, 1f));
            }

            var first = section.Areas[0];
            GUI.Label(new Rect(rect.x + (float)first.Left * rect.width + 4, rect.y + (float)first.Top * rect.height + 2, 200, 24), section.Section, _label!);
        }
    }

    // A sprite trimmed in its texture covers only part of its rect, placed by its texture rect's offset from the bottom left.
    private static void DrawSprite(Rect rect, Sprite sprite)
    {
        var texture = sprite.texture;
        var source = sprite.textureRect;
        var offset = sprite.textureRectOffset;
        var scale = rect.width / sprite.rect.width;
        var target = new Rect(rect.x + offset.x * scale, rect.yMax - (offset.y + source.height) * scale, source.width * scale, source.height * scale);
        GUI.DrawTextureWithTexCoords(target, texture,
            new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height));
    }

    private static void Outline(Rect r, Color color)
    {
        Fill(new Rect(r.x, r.y, r.width, 1), color);
        Fill(new Rect(r.x, r.yMax - 1, r.width, 1), color);
        Fill(new Rect(r.x, r.y, 1, r.height), color);
        Fill(new Rect(r.xMax - 1, r.y, 1, r.height), color);
    }

    private static void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
