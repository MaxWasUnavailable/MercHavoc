using UnityEngine;

namespace MercHavoc.Damage;

/// <summary>
///     The colours of the schematic paper doll, on the mission HUD and wherever a chassis picture can't be tinted: a part
///     fills with green, amber below half and red below a quarter of its structure, over an empty or destroyed ground.
/// </summary>
public static class SectionColors
{
    /// <summary>The ground of an intact part, the unfilled share.</summary>
    public static readonly Color Empty = new(0.15f, 0.15f, 0.15f, 0.9f);

    /// <summary>The ground of a destroyed part.</summary>
    public static readonly Color Destroyed = new(0.35f, 0.08f, 0.08f, 0.95f);

    private static readonly Color Healthy = new(0.4f, 0.6f, 0.4f, 1f);
    private static readonly Color Damaged = new(0.8f, 0.6f, 0.1f, 1f);
    private static readonly Color Critical = new(0.75f, 0.18f, 0.12f, 1f);

    /// <summary>The fill of a part with <paramref name="fraction" /> of its structure left.</summary>
    public static Color Fill(float fraction) => fraction < 0.25f ? Critical : fraction < 0.5f ? Damaged : Healthy;
}
