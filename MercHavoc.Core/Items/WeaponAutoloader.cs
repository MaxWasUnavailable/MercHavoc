using System.Collections.Generic;

namespace MercHavoc.Core.Items;

/// <summary>
///     An autoloader: the weapon takes rounds back into its magazine one at a time once it has stopped firing for
///     <paramref name="Delay" /> seconds, at <paramref name="Rate" /> rounds a second, or at its reload rate (its magazine over
///     its reload time) without one. Fired dry, it reloads in full in its reload time, as any weapon does.
/// </summary>
/// <param name="Delay">The seconds after the weapon stops firing before the first round comes back.</param>
/// <param name="Rate">The rounds a second it takes back, or null for its reload rate.</param>
public sealed record WeaponAutoloader(double Delay, double? Rate = null)
{
    /// <summary>The game's recharge delay, in seconds.</summary>
    public const double GameDelay = 0.5;

    /// <summary>An autoloader with the game's recharge delay and the weapon's reload rate.</summary>
    public static readonly WeaponAutoloader Plain = new(GameDelay);

    /// <summary>The card keyword <see cref="CardKeywords.Autoloader" />, its <c>delay</c> in seconds ("0.5 s").</summary>
    public IReadOnlyList<CardKeyword> Keywords =>
        [new CardKeyword(CardKeywords.Autoloader, new Dictionary<string, string> { ["delay"] = CardKeywords.Seconds(Delay) })];

    /// <summary>The stat rows for the player: "Recharge Rate" ("3/s") where it has a rate of its own.</summary>
    public IReadOnlyList<StatRow> Rows => Rate is { } rate ? [new StatRow("Recharge Rate", $"{CardKeywords.Number(rate)}/s")] : [];

    /// <summary>
    ///     The reload time that spaces a top-up of a magazine of <paramref name="rounds" /> at <paramref name="rate" /> rounds a
    ///     second, for a weapon that spawned with <paramref name="reloadTime" /> from a template with
    ///     <paramref name="templateReloadTime" />: what scales the reload time as the weapon spawns (module abilities) scales the
    ///     top-up alike, and the vehicle's reload speed divides it again as it fires, as it does the reload time.
    /// </summary>
    public static double TopUpTime(int rounds, double rate, double reloadTime, double templateReloadTime) =>
        rounds / rate * (reloadTime / templateReloadTime);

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
