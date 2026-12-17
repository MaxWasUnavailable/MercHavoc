using System;
using System.Collections.Generic;
using System.Linq;
using ManagerData;
using MercHavoc.Common.Gui;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Pictures;
using UnityEngine;

namespace MercHavoc.Damage.Hud;

/// <summary>
///     A vehicle's sections on the mission HUD, live: its chassis drawing turned to face up and tinted by the state of
///     each section and the hull (<see cref="SectionPictures" />), or the schematic doll (<see cref="DollLayout" />) for
///     a chassis whose drawing can't be tinted, and the readout of each part's condition. The plugin draws the player's
///     vehicle in the bottom-left corner (<see cref="PaperDoll" />) unless another plugin shows it in its own HUD
///     (<see cref="HostedWhile" />). Call the drawing methods from <c>OnGUI</c>.
/// </summary>
public static class SectionHud
{
    private static readonly Vector2[] ShadowOffsets = [new(-1, 0), new(1, 0), new(0, -1), new(0, 1)];
    private const int ShadeBits = 3;
    private const int MaxPackedSections = 20;

    // The tinted pictures drawn so far, by chassis, drawing, cross and shades: a hit skips building the shades' text key
    // SectionPictures caches by, which costs more than the draw.
    private static readonly Dictionary<(string Chassis, Sprite Picture, bool Cross, long Shades, int Names), Sprite> Drawn = new();

    /// <summary>
    ///     True while another plugin shows the player's sections in its own HUD; the plugin's corner panel is not drawn
    ///     then.
    /// </summary>
    public static Func<bool> HostedWhile { get; set; } = () => false;

    /// <summary>
    ///     True while the player's sections belong on the HUD: the plugin's <c>[Hud] PaperDoll</c> setting is on and no
    ///     screen covers the mission (<see cref="SectionDamage.PaperDollHidden" />).
    /// </summary>
    public static bool Shown => Configured && !SectionDamage.PaperDollHidden;

    internal static bool Configured { get; set; }

    /// <summary>The vehicle's pooled health as a fraction of full.</summary>
    public static double Hull(SectionedVehicle vehicle) => Hull(vehicle.Pooled);

    /// <summary>The pooled health <paramref name="pooled" /> as a fraction of full, 0 for none.</summary>
    public static double Hull(HealthHandler? pooled) =>
        pooled == null || pooled._maxHealth <= 0 ? 0 : Mathf.Clamp01(pooled._currentHealth / pooled._maxHealth);

    /// <summary>The hull's and each section's condition, as the HUD lists them beside the picture.</summary>
    public static IReadOnlyList<ReadoutLine> Readout(SectionedVehicle vehicle) => SectionReadout.Of(Hull(vehicle), vehicle.Snapshot());

    /// <summary>The colour of <paramref name="shade" /> (<see cref="DamageShades.Color" />), as the chassis pictures and readouts draw it.</summary>
    public static Color ColorOf(DamageShade shade)
    {
        var (r, g, b) = DamageShades.Color(shade);
        return new Color32(r, g, b, 255);
    }

    /// <summary>
    ///     Draws <paramref name="vehicle" />'s tinted chassis drawing facing up, as large as fits <paramref name="box" />,
    ///     with <paramref name="cross" /> an X over each destroyed section; or the schematic doll if the drawing can't be tinted.
    /// </summary>
    public static void DrawPicture(Rect box, SectionedVehicle vehicle, bool cross) =>
        DrawPicture(box, vehicle.Chassis, vehicle.Loadout, Hull(vehicle), vehicle.Sections.Select(s => (s.SectionName, s.State.Structure)), cross);

    /// <summary>
    ///     Draws the picture of a vehicle by its chassis, <paramref name="loadout" />, hull condition and sections' structure
    ///     (none for a vehicle without weapon sections, which has no <see cref="SectionedVehicle" />), as
    ///     <see cref="DrawPicture(Rect, SectionedVehicle, bool)" /> does. Never draws nothing: without a tintable drawing the doll is drawn.
    /// </summary>
    public static void DrawPicture(Rect box, string chassis, PlayerLoadoutData? loadout, double hull, IEnumerable<(string Section, double Structure)> sections,
        bool cross)
    {
        var parts = sections.ToList();
        var item = loadout == null ? null : loadout.SelectedVehicleItem;
        var picture = item == null ? null : item.PreviewOutline;
        var drawn = picture == null ? null : DrawnKey(chassis, picture, cross, hull, parts);
        if (drawn is { } known && Drawn.TryGetValue(known, out var sprite) && sprite != null)
        {
            DrawFacingUp(box, sprite);
            return;
        }

        var tinted = SectionPictures.Tint(chassis, PictureKind.Drawing, picture, PictureShades.From(hull, parts), cross);
        if (tinted == null)
        {
            DrawDoll(box, hull, parts);
            return;
        }

        if (drawn is { } key)
            Drawn[key] = tinted;
        DrawFacingUp(box, tinted);
    }

    // The key of a tinted picture in Drawn: the hull's and each section's shade packed into a number, with the sections'
    // names hashed; null for more sections than it packs.
    private static (string Chassis, Sprite Picture, bool Cross, long Shades, int Names)? DrawnKey(string chassis, Sprite picture, bool cross, double hull,
        IReadOnlyList<(string Section, double Structure)> sections)
    {
        if (sections.Count > MaxPackedSections)
            return null;
        long shades = (int)DamageShades.Of(hull);
        var names = 17;
        foreach (var (section, structure) in sections)
        {
            shades = shades << ShadeBits | (long)DamageShades.Of(structure);
            names = names * 31 + section.GetHashCode();
        }

        return (chassis, picture, cross, shades, names);
    }

    // The pictures face right; a quarter turn back makes them face up, with the left arm on the left as on the doll.
    private static void DrawFacingUp(Rect box, Sprite sprite)
    {
        var (width, height) = PictureFit.FacingUp(box.width, box.height, sprite.rect.width, sprite.rect.height);
        var center = box.center;
        var rect = new Rect(center.x - (float)width / 2, center.y - (float)height / 2, (float)width, (float)height);
        var texture = sprite.texture;
        var source = sprite.textureRect;
        var uv = new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height);

        var matrix = GUI.matrix;
        var previous = GUI.color;
        try
        {
            GUI.matrix = matrix * Matrix4x4.Translate(center) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, -90)) * Matrix4x4.Translate(-center);
            GUI.color = HudPaint.Outline;
            foreach (var offset in ShadowOffsets)
                GUI.DrawTextureWithTexCoords(new Rect(rect.position + offset * 1.5f, rect.size), texture, uv);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(rect, texture, uv);
        }
        finally
        {
            GUI.matrix = matrix;
            GUI.color = previous;
        }
    }

    // The schematic doll as large as fits the box: each part filled by its structure left, a destroyed one on red.
    private static void DrawDoll(Rect box, double hull, IReadOnlyList<(string Section, double Structure)> sections)
    {
        var doll = DollLayout.Of(sections.Select(s => s.Section));
        var scale = Mathf.Min(box.width / (float)doll.Width, box.height / (float)doll.Height);
        var x = box.center.x - (float)doll.Width * scale / 2;
        var y = box.center.y - (float)doll.Height * scale / 2;
        foreach (var part in doll.Parts)
        {
            var rect = new Rect(x + (float)part.X * scale, y + (float)part.Y * scale, (float)part.Width * scale, (float)part.Height * scale);
            var present = part.Section == null ? (Section: "", Structure: hull) : sections.FirstOrDefault(s => s.Section == part.Section);
            if (part.Section != null && present.Section != part.Section)
            {
                HudPaint.Fill(rect, SectionColors.Empty);
                continue;
            }

            var fraction = (float)present.Structure;
            HudPaint.Fill(rect, present.Structure <= 0 ? SectionColors.Destroyed : SectionColors.Empty);
            if (present.Structure > 0)
                HudPaint.Fill(part.Vertical
                    ? new Rect(rect.x, rect.yMax - rect.height * fraction, rect.width, rect.height * fraction)
                    : new Rect(rect.x, rect.y, rect.width * fraction, rect.height), SectionColors.Fill(present.Structure));
        }
    }
}
