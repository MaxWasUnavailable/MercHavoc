using System.Globalization;

namespace MercHavoc.Core.Items;

/// <summary>
///     An autoloader: the weapon takes rounds back into its magazine one at a time, at its reload rate, once it has stopped
///     firing for <see cref="Delay" />. Fired dry, it reloads in full as any weapon does.
/// </summary>
public static class WeaponAutoloader
{
    /// <summary>The seconds after the weapon stops firing before the first round comes back: the game's recharge delay.</summary>
    public const float Delay = 0.5f;

    /// <summary>The stat row for the player: "Autoloader", "after 0.5 s".</summary>
    public static (string Name, string Value) Row { get; } = ("Autoloader", $"after {Delay.ToString("0.##", CultureInfo.InvariantCulture)} s");

    /// <summary>
    ///     Why an autoloader can't go on a weapon with a magazine of <paramref name="rounds" /> that takes
    ///     <paramref name="roundsPerShot" /> rounds a shot, a round per projectile of its salvo, and that already
    ///     <paramref name="recharges" />; null if it can. A weapon that fires a salvo without checking its magazine would fire
    ///     rounds a partly recharged magazine doesn't hold.
    /// </summary>
    public static string? Problem(int rounds, int roundsPerShot, bool recharges)
    {
        if (recharges)
            return "it already recharges";
        if (rounds <= roundsPerShot)
            return "a shot empties its magazine";
        return roundsPerShot > 1 ? $"it takes a round per projectile of a salvo of {roundsPerShot}" : null;
    }
}
