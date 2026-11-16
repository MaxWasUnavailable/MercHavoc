using System.Globalization;
using System.Linq;
using MercHavoc.Damage.Core;
using UnityEngine;

namespace MercHavoc.Damage.Hud;

/// <summary>
///     A small IMGUI paper doll of the player's vehicle in the bottom-left corner: the hull with the pooled health in the
///     middle, the left and right arm sections beside it (the hull takes the full width on a vehicle without arm
///     sections), other sections as bars below, each named as the player reads it (<see cref="SectionNames" />). Each part
///     fills by its remaining
///     structure and is green, amber below half and red below a quarter; a destroyed section shows an X.
/// </summary>
internal static class PaperDoll
{
    private static readonly Color Panel = new(0f, 0f, 0f, 0.55f);
    private static readonly Color Empty = new(0.15f, 0.15f, 0.15f, 0.9f);
    private static readonly Color Healthy = new(0.4f, 0.6f, 0.4f, 1f);
    private static readonly Color Damaged = new(0.8f, 0.6f, 0.1f, 1f);
    private static readonly Color Critical = new(0.75f, 0.18f, 0.12f, 1f);
    private static readonly Color Destroyed = new(0.35f, 0.08f, 0.08f, 0.95f);

    private static GUIStyle? _label;
    private static int _labelSize;

    public static void Draw(SectionedVehicle vehicle)
    {
        var scale = Screen.height / 1080f;
        var left = vehicle.Find("arm-left");
        var right = vehicle.Find("arm-right");
        var others = vehicle.Sections.Where(s => s != left && s != right).ToList();

        float armWidth = 52 * scale, hullWidth = 64 * scale, height = 86 * scale, gap = 4 * scale, pad = 6 * scale;
        float titleHeight = 18 * scale, barHeight = 20 * scale, margin = 16 * scale;
        var width = armWidth * 2 + hullWidth + gap * 2;
        var totalHeight = titleHeight + height + others.Count * (barHeight + gap);
        var x = margin + pad;
        var y = Screen.height - margin - pad - totalHeight;

        var label = Label(Mathf.RoundToInt(13 * scale));
        Fill(new Rect(x - pad, y - pad, width + pad * 2, totalHeight + pad * 2), Panel);
        GUI.Label(new Rect(x, y, width, titleHeight), "SECTIONS", label);
        y += titleHeight;

        var pooled = vehicle.Pooled;
        var hull = pooled._maxHealth > 0 ? Mathf.Clamp01(pooled._currentHealth / pooled._maxHealth) : 0f;
        var hullText = $"HULL\n{Percent(hull)}";
        if (left == null && right == null)
            Bar(new Rect(x, y, width, height), hullText, hull, hull <= 0, vertical: true, label);
        else
        {
            Part(new Rect(x, y, armWidth, height), left, label);
            Bar(new Rect(x + armWidth + gap, y, hullWidth, height), hullText, hull, hull <= 0, vertical: true, label);
            Part(new Rect(x + armWidth + hullWidth + gap * 2, y, armWidth, height), right, label);
        }

        y += height + gap;

        foreach (var section in others)
        {
            Part(new Rect(x, y, width, barHeight), section, label, vertical: false);
            y += barHeight + gap;
        }
    }

    // A vertical part stacks its name's words ("LEFT", "ARM") over its value; a bar keeps them on one line.
    private static void Part(Rect rect, WeaponSection? section, GUIStyle label, bool vertical = true)
    {
        if (section == null)
        {
            Fill(rect, Empty);
            return;
        }

        var state = section.State;
        var name = SectionNames.Display(section.SectionName).ToUpperInvariant();
        var value = state.Destroyed ? "X" : Percent(state.Structure);
        Bar(rect, vertical ? $"{name.Replace(' ', '\n')}\n{value}" : $"{name} {value}", (float)state.Structure, state.Destroyed, vertical, label);
    }

    private static void Bar(Rect rect, string text, float fraction, bool destroyed, bool vertical, GUIStyle label)
    {
        Fill(rect, destroyed ? Destroyed : Empty);
        if (!destroyed)
        {
            var color = fraction < 0.25f ? Critical : fraction < 0.5f ? Damaged : Healthy;
            Fill(vertical
                ? new Rect(rect.x, rect.yMax - rect.height * fraction, rect.width, rect.height * fraction)
                : new Rect(rect.x, rect.y, rect.width * fraction, rect.height), color);
        }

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
