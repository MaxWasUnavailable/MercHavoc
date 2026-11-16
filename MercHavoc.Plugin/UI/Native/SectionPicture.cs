using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Pictures;
using MercHavoc.Plugin.Scenarios;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>A unit's damage as its chassis picture shows it: the hull's condition and the damaged sections.</summary>
internal sealed class UnitDamage(string chassis, double hull, IReadOnlyList<SectionCondition> sections)
{
    /// <summary>The unit's chassis identifier.</summary>
    public string Chassis { get; } = chassis;

    /// <summary>The hull's condition as a fraction of full.</summary>
    public double Hull { get; } = hull;

    /// <summary>The damaged sections.</summary>
    public IReadOnlyList<SectionCondition> Sections { get; } = sections;

    /// <summary>The damage of <paramref name="unit" />, with <paramref name="hull" /> in place of its condition if given.</summary>
    public static UnitDamage Of(UnitInstance unit, double? hull = null) => new(unit.Chassis, hull ?? unit.Condition, unit.Sections);

    /// <summary>True for a unit at full condition without damaged sections, whose picture stays as the game draws it.</summary>
    public bool IsUndamaged => Hull >= 1 && Sections.All(s => s.Structure >= 1);

    /// <summary>The shades the picture is tinted with.</summary>
    public PictureShades Shades => PictureShades.From(Hull, Sections.Select(s => (s.Section, s.Structure)));

    /// <summary>The sections shown: those the chassis is known to have, then other damaged ones.</summary>
    public IReadOnlyList<string> SectionNames =>
        SectionPictures.KnownSections(Chassis).Concat(Sections.Select(s => s.Section)).Distinct().ToList();

    /// <summary>The condition of <paramref name="section" />, or null while it is undamaged.</summary>
    public SectionCondition? Section(string section) => Sections.FirstOrDefault(s => s.Section == section);
}

/// <summary>
///     A unit's chassis picture with each section's line art, and the hull's, in the colour of its state (green, amber
///     below half, red when destroyed; see <see cref="SectionPictures" />). The small form uses the tile icon (unit tiles,
///     debrief rows); the large form the vehicle builder's drawing, with an X over each destroyed section and the hull's
///     and each section's condition and lost weapons listed beside it. A chassis without a mask that fits its picture
///     shows the schematic doll of the mission HUD instead (<see cref="DollLayout" />, <see cref="SectionColors" />). An
///     undamaged unit shows the picture as the game draws it.
/// </summary>
internal static class SectionPicture
{
    private const float SmallSize = 64f;
    private const float LargeWidth = 240f;
    private const float LargeHeight = 170f;
    private const float Spacing = 16f;

    /// <summary>Tints the preview of a unit's tile, or puts the doll without labels in its place.</summary>
    public static void OnTile(NativeTile tile, ItemData? chassis, UnitDamage damage)
    {
        var preview = tile.Preview;
        if (preview == null || chassis == null || damage.IsUndamaged)
            return;
        var tinted = SectionPictures.Tint(damage.Chassis, PictureKind.Tile, chassis.Preview32, damage.Shades, false);
        if (tinted != null)
        {
            preview.sprite = tinted;
            return;
        }

        preview.enabled = false;
        Doll(preview.transform, damage, false);
    }

    /// <summary>The small form: the tinted tile icon, or the doll without labels, in a square box.</summary>
    public static RectTransform Small(Transform parent, ItemData? chassis, UnitDamage damage)
    {
        var box = Box(parent, SmallSize, SmallSize);
        Picture(box, chassis == null ? null : chassis.Preview32, PictureKind.Tile, damage, false);
        return box;
    }

    /// <summary>The large form: the tinted builder drawing, or the labelled doll, with the hull's and sections' condition beside it.</summary>
    public static RectTransform Large(Transform parent, GameItems items, UnitDamage damage)
    {
        var row = NativeWidgets.Row(parent, Spacing, false);
        var box = Box(row, LargeWidth, LargeHeight);
        var chassis = items.Find(damage.Chassis);
        Picture(box, chassis == null ? null : chassis.PreviewOutline, PictureKind.Drawing, damage, true);

        var list = NativeWidgets.Column(row, 2f);
        NativeWidgets.Layout(list).flexibleWidth = 1f;
        NativeWidgets.Label(list, $"Hull: {Percent(damage.Hull)}", Color(DamageShades.Of(damage.Hull)));
        foreach (var name in damage.SectionNames)
        {
            var section = damage.Section(name);
            var structure = section?.Structure ?? 1;
            var state = section is { Destroyed: true }
                ? $"destroyed{(section.Items.Count == 0 ? "" : $" ({string.Join(", ", section.Items.Select(items.Name))})")}"
                : Percent(structure);
            NativeWidgets.Label(list, $"{Formats.Capitalised(Damage.Core.SectionNames.Display(name))}: {state}", Color(DamageShades.Of(structure)));
        }

        return row;
    }

    private static void Picture(RectTransform box, Sprite? picture, PictureKind kind, UnitDamage damage, bool large)
    {
        var sprite = picture == null || damage.IsUndamaged ? picture : SectionPictures.Tint(damage.Chassis, kind, picture, damage.Shades, large);
        if (sprite == null)
        {
            Doll(box, damage, large);
            return;
        }

        var image = Rect(box, "MercHavoc.SectionPicture").gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    // The schematic doll, as large as fits the parent: the hull between the arms, other sections as bars below.
    private static void Doll(Transform parent, UnitDamage damage, bool labels)
    {
        var layout = DollLayout.Of(damage.SectionNames);
        var root = Rect(parent, "MercHavoc.SectionDoll");
        var fitter = root.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = (float)(layout.Width / layout.Height);

        foreach (var part in layout.Parts)
        {
            var section = part.Section == null ? null : damage.Section(part.Section);
            var known = part.Section == null || damage.SectionNames.Contains(part.Section);
            var fraction = (float)(part.Section == null ? damage.Hull : section?.Structure ?? 1);
            var destroyed = known && fraction <= 0;

            var box = Rect(root, $"MercHavoc.DollPart {part.Section ?? "hull"}");
            box.anchorMin = new Vector2((float)(part.X / layout.Width), 1f - (float)((part.Y + part.Height) / layout.Height));
            box.anchorMax = new Vector2((float)((part.X + part.Width) / layout.Width), 1f - (float)(part.Y / layout.Height));
            Fill(box, destroyed ? SectionColors.Destroyed : SectionColors.Empty);
            if (known && !destroyed)
            {
                var fill = Rect(box, "MercHavoc.DollFill");
                fill.anchorMax = part.Vertical ? new Vector2(1f, fraction) : new Vector2(fraction, 1f);
                Fill(fill, SectionColors.Fill(fraction));
            }

            if (labels && known)
                Label(box, part, destroyed ? "X" : Percent(fraction));
        }
    }

    private static void Label(RectTransform box, DollPart part, string value)
    {
        var name = part.Section == null ? "HULL" : Damage.Core.SectionNames.Display(part.Section).ToUpperInvariant();
        var label = NativeWidgets.Label(box, part.Vertical ? $"{name.Replace(' ', '\n')}\n{value}" : $"{name} {value}");
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMin = 8f;
        label.fontSizeMax = 16f;
        var rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // A box of a fixed size in a layout group.
    private static RectTransform Box(Transform parent, float width, float height)
    {
        var box = Rect(parent, "MercHavoc.SectionPictureBox");
        var layout = NativeWidgets.Layout(box);
        layout.minWidth = layout.preferredWidth = width;
        layout.minHeight = layout.preferredHeight = height;
        layout.flexibleWidth = 0f;
        return box;
    }

    // A rect filling its parent.
    private static RectTransform Rect(Transform parent, string name)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static void Fill(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static Color Color(DamageShade shade)
    {
        var (r, g, b) = PictureTint.LineColor(shade);
        return new Color32(r, g, b, 255);
    }

    private static string Percent(double fraction) => $"{(int)Math.Floor(fraction * 100 + 1e-9)}%";
}
