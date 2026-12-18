using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The objective brackets around escorted units (the HUD indicator <c>ObjectiveTacMapMarker</c> puts under each of the
///     objective's targets): a faint orange in place of the objective's colour, which the indicator's glow material turns
///     into a bright, glowing bracket, so the units read as the player's own rather than as targets.
/// </summary>
internal static class EscortBrackets
{
    private static readonly Color Faint = new(0.65f, 0.38f, 0f, 0.35f);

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
