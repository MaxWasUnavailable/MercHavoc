using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Outfits;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Reputations;

/// <summary>What a faction sends on top of its force as the opposing force of a contract, by how little it likes the outfit.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum Hostility
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>The level of additional reinforcements.</summary>
    Reinforcements,

    /// <summary>The level of a kill squad, the highest.</summary>
    KillSquad
}

/// <summary>A step of the difficulty ceiling.</summary>
/// <param name="From">The lowest notoriety it applies at.</param>
/// <param name="Difficulty">The highest difficulty offered.</param>
public sealed record CeilingStep(int From, int Difficulty);

/// <summary>What a contract changes the outfit's notoriety by.</summary>
/// <param name="Completed">Notoriety gained on completion.</param>
/// <param name="Failed">Notoriety lost on any other ending.</param>
public sealed record NotorietyStakes(int Completed, int Failed);

/// <summary>How notoriety grows and what it allows.</summary>
/// <param name="Max">The highest notoriety; the lowest is 0.</param>
/// <param name="Ceilings">The difficulty ceiling's steps, lowest first; the first is from 0.</param>
/// <param name="Stakes">
///     A contract's stakes by how far its difficulty is below the ceiling: at or above the ceiling first; the last covers
///     every difficulty further below.
/// </param>
public sealed record NotorietyRules(int Max, IReadOnlyList<CeilingStep> Ceilings, IReadOnlyList<NotorietyStakes> Stakes)
{
    /// <summary>The highest difficulty offered at <paramref name="notoriety" />.</summary>
    public int CeilingAt(int notoriety) => Ceilings.Last(step => step.From <= notoriety).Difficulty;

    /// <summary>The first ceiling step above <paramref name="notoriety" />, or null at the last one.</summary>
    public CeilingStep? NextCeiling(int notoriety) => Ceilings.FirstOrDefault(step => step.From > notoriety);

    /// <summary>The stakes of a contract of <paramref name="difficulty" /> posted under <paramref name="ceiling" />.</summary>
    public NotorietyStakes StakesOf(int difficulty, int ceiling) => Stakes[Math.Clamp(ceiling - difficulty, 0, Stakes.Count - 1)];
}

/// <summary>A range of standing with a faction.</summary>
/// <param name="Name">Its word for the player.</param>
/// <param name="From">Its lowest standing.</param>
/// <param name="Offers">The weights of the difficulties an employer offers: the ceiling first, then one below it and so on.</param>
/// <param name="Pay">The factor on an employer's pay and bonuses.</param>
/// <param name="Hostility">What the faction sends as the opposing force.</param>
public sealed record StandingBand(string Name, int From, IReadOnlyList<int> Offers, double Pay, Hostility Hostility);

/// <summary>What standing with a faction means.</summary>
/// <param name="Cap">The highest standing; the lowest is its negative.</param>
/// <param name="MarketAccess">The standing from which a faction's own market stock opens.</param>
/// <param name="MarketPreview">The standing from which a faction's own market stock is shown, locked below <paramref name="MarketAccess" />.</param>
/// <param name="FailureFactors">
///     The factor on a contract's standing gain that failing it costs with the employer, by mission type; a type without
///     one has 1.
/// </param>
/// <param name="Bands">The bands, lowest first; the first starts at the lowest standing.</param>
public sealed record StandingRules(
    int Cap,
    int MarketAccess,
    IReadOnlyDictionary<string, double> FailureFactors,
    IReadOnlyList<StandingBand> Bands,
    int MarketPreview)
{
    /// <summary>
    ///     The standing lost with the employer for failing a contract of the mission type <paramref name="type" /> whose
    ///     completion gains <paramref name="gain" />: the gain times the type's factor, rounded (a half up), at least 1.
    /// </summary>
    public int FailureLoss(int gain, string? type) =>
        Math.Max(1, (int)Math.Round(gain * (type != null && FailureFactors.TryGetValue(type, out var factor) ? factor : 1), MidpointRounding.AwayFromZero));

    /// <summary>The band of <paramref name="standing" />.</summary>
    public StandingBand BandAt(int standing) => Bands.Last(band => band.From <= standing);

    /// <summary>
    ///     The tone of <paramref name="standing" />: normal in the band of 0, good in those above it, and below it a warning,
    ///     or an alert where the band is hostile.
    /// </summary>
    public StatusTone ToneAt(int standing)
    {
        var band = BandAt(standing);
        var neutral = BandAt(0);
        return band == neutral ? StatusTone.Normal
            : band.From > neutral.From ? StatusTone.Good
            : band.Hostility == Hostility.None ? StatusTone.Warning
            : StatusTone.Alert;
    }
}

/// <summary>The board's one easy contract.</summary>
/// <param name="FromCeiling">The lowest ceiling a board has it at.</param>
/// <param name="BelowCeiling">How far below the ceiling its highest difficulty is.</param>
/// <param name="Notoriety">What it changes notoriety by.</param>
/// <param name="MaxStandingGain">The most standing its completion gains.</param>
public sealed record EasySlotRules(int FromCeiling, int BelowCeiling, NotorietyStakes Notoriety, int MaxStandingGain);

/// <summary>The reputation content, and the factions it is kept with.</summary>
/// <param name="Notoriety">Notoriety.</param>
/// <param name="Standing">Standing.</param>
/// <param name="EasySlot">The easy contract.</param>
/// <param name="Factions">All factions.</param>
public sealed record ReputationRules(NotorietyRules Notoriety, StandingRules Standing, EasySlotRules EasySlot, IReadOnlyList<Faction> Factions)
{
    /// <summary>The faction with <paramref name="id" />, or null.</summary>
    public Faction? Faction(string id) => Factions.FirstOrDefault(f => f.Id == id);
}
