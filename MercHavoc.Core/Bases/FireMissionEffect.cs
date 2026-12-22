using System.Collections.Generic;
using System.Globalization;

namespace MercHavoc.Core.Bases;

/// <summary>
///     A strike the player can call once in a contract's mission (<see cref="FireMissions" />): one of the game's artillery
///     support items, as it is or with numbers of its own.
/// </summary>
/// <param name="Item">The support item whose strike it is.</param>
/// <param name="Shells">How many shells fall; the item's number if left out.</param>
/// <param name="Circle">The radius of the circle they fall in; the item's if left out.</param>
/// <param name="Seconds">The seconds from the first shell to the last; the item's if left out.</param>
/// <param name="Damage">A shell's damage where it hits; the item's if left out.</param>
/// <param name="Blast">The radius of a shell's blast; the item's if left out.</param>
/// <param name="Rocket">The weapon whose projectile the shells look like; the item's own shells if left out.</param>
public sealed record FireMissionEffect(string Item, int? Shells = null, double? Circle = null, double? Seconds = null, int? Damage = null, double? Blast = null, string? Rocket = null) : BaseEffect
{
    // The most shells and the widest circle a strike of the game takes.
    private const int MaxShells = 256, MaxCircle = 64;

    /// <inheritdoc />
    public override string Describe() =>
        "1 strike per contract" + (Shells is { } shells ? $": {shells} {(Rocket == null ? "shells" : "rockets")}{(Seconds is { } seconds ? $" in {seconds.ToString("0.#", CultureInfo.InvariantCulture)} s" : "")}" : "");

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        if (string.IsNullOrWhiteSpace(Item))
            yield return "has no item";
        if (Shells is < 1 or > MaxShells)
            yield return $"shells must be from 1 to {MaxShells}";
        if (Circle is < 1 or > MaxCircle)
            yield return $"circle must be from 1 to {MaxCircle}";
        if (Seconds < 0)
            yield return "seconds can't be negative";
        if (Damage < 1)
            yield return "damage must be at least 1";
        if (Blast <= 0)
            yield return "blast must be above 0";
    }
}
