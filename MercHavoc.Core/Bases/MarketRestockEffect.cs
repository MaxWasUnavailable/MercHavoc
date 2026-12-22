using System.Collections.Generic;

namespace MercHavoc.Core.Bases;

/// <summary>Shortens the days between the market's restocks; several add up (<see cref="OutfitBase.RestockDays" />).</summary>
/// <param name="Percent">The share of the outfit's interval taken off, from 1 to 99.</param>
public sealed record MarketRestockEffect(int Percent) : BaseEffect
{
    /// <inheritdoc />
    public override string Describe() => $"Restock {Percent}% sooner";

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        if (Percent is < 1 or > 99)
            yield return "percent must be from 1 to 99";
    }
}
