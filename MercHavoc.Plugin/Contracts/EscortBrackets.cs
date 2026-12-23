using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The objective brackets around escorted units (the HUD indicator <c>ObjectiveTacMapMarker</c> puts under each of the
///     objective's targets): the frame of the field marks alone, in a faint shade of the colour to defend, which the
///     indicator's glow material brightens, so the units read as the player's own rather than as targets.
/// </summary>
internal static class EscortBrackets
{
    private static readonly Color Faint = new(0f, 0.24f, 0.7f, 0.3f);

    /// <summary>Makes the bracket under <paramref name="mark" /> faint; false while it has none yet.</summary>
    public static bool Soften(GameObject mark)
    {
        var bracket = mark.GetComponentInChildren<SpriteRenderer>(true);
        if (bracket == null)
            return false;
        bracket.sprite = MarkPictures.Frame();
        bracket.color = Faint;
        return true;
    }
}
