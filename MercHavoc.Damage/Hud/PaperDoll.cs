using System.Globalization;
using System.Linq;
using MercHavoc.Damage.Core;
using UnityEngine;

namespace MercHavoc.Damage.Hud;

/// <summary>
///     A small IMGUI paper doll of the player's vehicle in the bottom-left corner, laid out by <see cref="DollLayout" />:
///     the hull with the pooled health between the arm sections, other sections as bars below, each named as the player
///     reads it (<see cref="SectionNames" />). Each part fills by its remaining structure in the <see cref="SectionColors" />;
///     a destroyed section shows an X.
/// </summary>
internal static class PaperDoll
{
    private static readonly Color Panel = new(0f, 0f, 0f, 0.55f);

    private static GUIStyle? _label;
    private static int _labelSize;

    public static void Draw(SectionedVehicle vehicle)
    {
        var scale = Screen.height / 1080f;
        var doll = DollLayout.Of(vehicle.Sections.Select(s => s.SectionName));
        float pad = 6 * scale, titleHeight = 18 * scale, margin = 16 * scale;
        var width = (float)doll.Width * scale;
        var totalHeight = titleHeight + (float)doll.Height * scale;
        var x = margin + pad;
        var y = Screen.height - margin - pad - totalHeight;

        var label = Label(Mathf.RoundToInt(13 * scale));
        Fill(new Rect(x - pad, y - pad, width + pad * 2, totalHeight + pad * 2), Panel);
        GUI.Label(new Rect(x, y, width, titleHeight), "SECTIONS", label);
        y += titleHeight;

        var pooled = vehicle.Pooled;
        var hull = pooled._maxHealth > 0 ? Mathf.Clamp01(pooled._currentHealth / pooled._maxHealth) : 0f;
        foreach (var part in doll.Parts)
        {
            var rect = new Rect(x + (float)part.X * scale, y + (float)part.Y * scale, (float)part.Width * scale, (float)part.Height * scale);
            if (part.Section == null)
                Bar(rect, $"HULL\n{Percent(hull)}", hull, hull <= 0, vertical: true, label);
            else
                Part(rect, vehicle.Find(part.Section), label, part.Vertical);
        }
    }

    // A vertical part stacks its name's words ("LEFT", "ARM") over its value; a bar keeps them on one line.
    private static void Part(Rect rect, WeaponSection? section, GUIStyle label, bool vertical)
    {
        if (section == null)
        {
            Fill(rect, SectionColors.Empty);
            return;
        }

        var state = section.State;
        var name = SectionNames.Display(section.SectionName).ToUpperInvariant();
        var value = state.Destroyed ? "X" : Percent(state.Structure);
        Bar(rect, vertical ? $"{name.Replace(' ', '\n')}\n{value}" : $"{name} {value}", (float)state.Structure, state.Destroyed, vertical, label);
    }

    private static void Bar(Rect rect, string text, float fraction, bool destroyed, bool vertical, GUIStyle label)
    {
        Fill(rect, destroyed ? SectionColors.Destroyed : SectionColors.Empty);
        if (!destroyed)
            Fill(vertical
                ? new Rect(rect.x, rect.yMax - rect.height * fraction, rect.width, rect.height * fraction)
                : new Rect(rect.x, rect.y, rect.width * fraction, rect.height), SectionColors.Fill(fraction));

        var shadow = new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height);
        var previous = label.normal.textColor;
        label.normal.textColor = Color.black;
        GUI.Label(shadow, text, label);
        label.normal.textColor = Color.white;
        GUI.Label(rect, text, label);
        label.normal.textColor = previous;
    }

    private static void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static GUIStyle Label(int size)
    {
        if (_label != null && _labelSize == size)
            return _label;
        _labelSize = size;
        return _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = size, fontStyle = FontStyle.Bold, wordWrap = false };
    }

    /// <summary>A fraction as a whole percentage, independent of the system culture ("71%").</summary>
    public static string Percent(double fraction) => fraction.ToString("0%", CultureInfo.InvariantCulture);
}
