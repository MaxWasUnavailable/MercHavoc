using System;

namespace MercHavoc.Core.Factions;

/// <summary>
///     The threat of a player-catalogue vehicle that a force fields, a catalogue's variant unit or a derived modded entry
///     alike: its market price (chassis and loadout) over <see cref="PricePerThreat" />.
/// </summary>
public static class PriceThreat
{
    /// <summary>The price that one point of threat stands for.</summary>
    public const int PricePerThreat = 3000;

    /// <summary>The threat of a vehicle priced <paramref name="price" />: its price over <see cref="PricePerThreat" />, rounded, at least 1.</summary>
    public static int Of(int price) => Math.Max(1, (int)Math.Round(price / (double)PricePerThreat, MidpointRounding.AwayFromZero));
}
