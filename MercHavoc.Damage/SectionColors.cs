using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using UnityEngine;

namespace MercHavoc.Damage;

/// <summary>
///     The colours of the schematic paper doll, on the mission HUD and wherever a chassis picture can't be tinted: a part
///     fills with a dimmed colour of its shade (<see cref="DamageShades" />), over an empty or destroyed ground.
/// </summary>
public static class SectionColors
{
    /// <summary>The ground of an intact part, the unfilled share.</summary>
    public static readonly Color Empty = new(0.15f, 0.15f, 0.15f, 0.9f);

    /// <summary>The ground of a destroyed part.</summary>
    public static readonly Color Destroyed = new(0.35f, 0.08f, 0.08f, 0.95f);

    // The fills are darker than the line art, so the doll's labels stay legible on them.
    private const float FillBrightness = 0.8f;

    /// <summary>The fill of a part with <paramref name="structure" /> left, as a fraction of full.</summary>
    public static Color Fill(double structure)
    {
        var color = SectionHud.ColorOf(DamageShades.Of(structure)) * FillBrightness;
        color.a = 1f;
        return color;
    }
}
