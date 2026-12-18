using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The objective brackets around escorted units (the HUD indicator <c>ObjectiveTacMapMarker</c> puts under each of the
///     objective's targets): a faint green, a darker shade of the destination's (<see cref="EscortGroup.DestinationColor" />),
///     as the indicator's glow material brightens it, in place of the objective's colour, which it turns into a bright,
///     glowing bracket, so the units read as the player's own rather than as targets.
/// </summary>
internal static class EscortBrackets
{
    private static readonly Color Faint = new(0.15f, 0.65f, 0.25f, 0.3f);

    /// <summary>Makes the bracket under <paramref name="mark" /> faint; false while it has none yet.</summary>
    public static bool Soften(GameObject mark)
    {
        var bracket = mark.GetComponentInChildren<SpriteRenderer>(true);
        if (bracket == null)
            return false;
        bracket.color = Faint;
        return true;
    }
}
