using System;
using System.Collections.Generic;
using System.Globalization;

namespace MercHavoc.Core.Items;

/// <summary>How a weapon jams.</summary>
/// <param name="ChancePercent">The chance, above 0 and at most 100, that a round jams it.</param>
/// <param name="ClearSeconds">The seconds a jam locks it.</param>
public sealed record WeaponJam(double ChancePercent, double ClearSeconds);

/// <summary>How a weapon heats up and cools.</summary>
/// <param name="PerShot">The heat a round adds; the weapon overheats at <see cref="Limit" />.</param>
/// <param name="CoolPerSecond">The heat it loses per second while it cools.</param>
public sealed record WeaponHeat(double PerShot, double CoolPerSecond)
{
    /// <summary>The heat at which every weapon overheats.</summary>
    public const double Limit = 100;

    // How close to the limit counts as at it, since added-up fractions may miss it.
    private const double Tolerance = 1e-6;

    /// <summary>The rounds that overheat the cold weapon, fired without letting up.</summary>
    public int ShotsToLimit => (int)Math.Ceiling((Limit - Tolerance) / PerShot);

    /// <summary>The heat after a round fired at <paramref name="heat" />, at most the <see cref="Limit" />.</summary>
    public double AfterShot(double heat) => heat + PerShot >= Limit - Tolerance ? Limit : heat + PerShot;
}

/// <summary>What locks a weapon as it fires (<see cref="WeaponLockout" />).</summary>
/// <param name="Jam">How it jams; null for a weapon that doesn't.</param>
/// <param name="Heat">How it heats up; null for a weapon that doesn't.</param>
public sealed record WeaponFaults(WeaponJam? Jam, WeaponHeat? Heat)
{
    /// <summary>The faults of a weapon that neither jams nor overheats.</summary>
    public static WeaponFaults None { get; } = new(null, null);

    /// <summary>
    ///     The card keywords: <see cref="CardKeywords.Jams" /> with its <c>chance</c> ("2%") and <c>clear</c> time ("1.5 s"),
    ///     and <see cref="CardKeywords.Overheats" /> with the <c>shots</c> to the limit ("50") and the seconds it takes to
    ///     <c>cool</c> from it ("4 s").
    /// </summary>
    public IReadOnlyList<CardKeyword> Keywords
    {
        get
        {
            var keywords = new List<CardKeyword>();
            if (Jam != null)
                keywords.Add(new CardKeyword(CardKeywords.Jams, new Dictionary<string, string>
                {
                    ["chance"] = $"{Jam.ChancePercent.ToString("0.#", CultureInfo.InvariantCulture)}%",
                    ["clear"] = CardKeywords.Seconds(Jam.ClearSeconds)
                }));
            if (Heat != null)
                keywords.Add(new CardKeyword(CardKeywords.Overheats, new Dictionary<string, string>
                {
                    ["shots"] = Heat.ShotsToLimit.ToString(CultureInfo.InvariantCulture),
                    ["cool"] = CardKeywords.Seconds(WeaponHeat.Limit / Heat.CoolPerSecond)
                }));
            return keywords;
        }
    }
}
