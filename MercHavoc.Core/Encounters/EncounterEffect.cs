using System;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Core.Worlds;
using MercHavoc.Damage.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Encounters;

/// <summary>What a change of an encounter is to.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum EncounterChangeKind
{
    /// <summary>Days added to the trip: <c>Amount</c>.</summary>
    Delay,

    /// <summary>Days that pass at once: <c>Amount</c>.</summary>
    Days,

    /// <summary>Funds: <c>Amount</c> Scrip.</summary>
    Scrip,

    /// <summary>Standing with the faction <c>Id</c>: <c>Amount</c>.</summary>
    Standing,

    /// <summary>The hull of the unit <c>Unit</c>: <c>Hull</c> is what it has afterwards, <c>Amount</c> the difference in percentage points.</summary>
    Hull,

    /// <summary><c>Amount</c> of the item <c>Id</c> for the stock.</summary>
    Item,

    /// <summary><c>Amount</c> plain pieces of the chassis <c>Id</c> for the stock.</summary>
    Piece,

    /// <summary>One more offer on the board, from the employer <c>Id</c>, or anybody without one.</summary>
    Offer,

    /// <summary>The front of the sector <c>Id</c> moves by <c>Amount</c> segments for <c>Side</c>.</summary>
    Front,

    /// <summary>The flag <c>Id</c> is set.</summary>
    SetFlag,

    /// <summary>The flag <c>Id</c> is cleared.</summary>
    ClearFlag
}

/// <summary>
///     A change an encounter makes, worked out as the choice is made (<see cref="EncounterEffect.Resolve" />), so that it is
///     the same whenever it is applied. The kinds say which fields count.
/// </summary>
/// <param name="Kind">What it changes.</param>
/// <param name="Line">What the player is told of it, or null for nothing.</param>
public sealed record EncounterChange(EncounterChangeKind Kind, string? Line)
{
    /// <summary>What is changed.</summary>
    public string? Id { get; init; }

    /// <summary>By how much.</summary>
    public int Amount { get; init; }

    /// <summary>The unit it is about.</summary>
    public int Unit { get; init; }

    /// <summary>The hull the unit has afterwards.</summary>
    public double Hull { get; init; }

    /// <summary>The holder a front moves for.</summary>
    public string? Side { get; init; }

    /// <summary>How <see cref="Line" /> reads: what the outfit gains or loses. A front and a flag are neither.</summary>
    [JsonIgnore]
    public StatusTone Tone => Kind switch
    {
        EncounterChangeKind.Delay or EncounterChangeKind.Days => StatusTone.Alert,
        EncounterChangeKind.Offer => StatusTone.Good,
        EncounterChangeKind.Front or EncounterChangeKind.SetFlag or EncounterChangeKind.ClearFlag => StatusTone.Normal,
        _ => Amount > 0 ? StatusTone.Good : Amount < 0 ? StatusTone.Alert : StatusTone.Normal
    };
}

/// <summary>Something an outcome of an encounter changes.</summary>
public abstract record EncounterEffect
{
    /// <summary>What it changes in <paramref name="situation" />, within its bounds, or null for nothing.</summary>
    public abstract EncounterChange? Resolve(EncounterSituation situation, SeededRandom random);
}

/// <summary>Days: added to the trip on the road, else passed at once.</summary>
public sealed record DaysEffect(int Days) : EncounterEffect
{
    /// <summary>The most days.</summary>
    public const int Most = 2;

    /// <inheritdoc />
    public override EncounterChange Resolve(EncounterSituation situation, SeededRandom random) => situation.OnTheRoad
        ? new EncounterChange(EncounterChangeKind.Delay, $"{Formats.Count(Days, "Day")} Longer on the Road") { Amount = Days }
        : new EncounterChange(EncounterChangeKind.Days, $"{Formats.Count(Days, "Day")} Passed") { Amount = Days };
}

/// <summary>Scrip received or paid; the funds never go below 0 by it.</summary>
public sealed record ScripEffect(int Amount) : EncounterEffect
{
    /// <summary>The most Scrip either way.</summary>
    public const int Most = 2000;

    /// <inheritdoc />
    public override EncounterChange? Resolve(EncounterSituation situation, SeededRandom random)
    {
        var amount = Math.Max(Amount, -Math.Max(0, situation.Company.Funds));
        return amount == 0 ? null : new EncounterChange(EncounterChangeKind.Scrip, $"{Formats.Signed(amount)} Scrip") { Amount = amount };
    }
}

/// <summary>Standing with a faction, within its cap.</summary>
public sealed record StandingEffect(string Faction, int Change) : EncounterEffect
{
    /// <summary>The largest change either way.</summary>
    public const int Most = 10;

    /// <inheritdoc />
    public override EncounterChange? Resolve(EncounterSituation situation, SeededRandom random)
    {
        var change = situation.Book.Reputation.StandingChange(Faction, Change);
        var name = situation.Contracts.Faction(Faction)?.Label ?? Faction;
        return change == 0 ? null : new EncounterChange(EncounterChangeKind.Standing, $"Standing with {name} {Formats.Signed(change)}") { Id = Faction, Amount = change };
    }
}

/// <summary>Hull repaired on the unit with the least of it, of those that can deploy.</summary>
public sealed record RepairEffect(double Hull) : EncounterEffect
{
    /// <inheritdoc />
    public override EncounterChange? Resolve(EncounterSituation situation, SeededRandom random) =>
        situation.FitUnits.Where(unit => unit.Condition < 1).OrderBy(unit => unit.Condition).FirstOrDefault() is { } worst
            ? HullChange(worst, Math.Min(1, worst.Condition + Hull))
            : null;

    internal static EncounterChange HullChange(UnitInstance unit, double hull) =>
        new(EncounterChangeKind.Hull, $"{unit}: Hull {unit.ConditionPercent}% to {Percentages.WholeOf(hull)}%")
        {
            Unit = unit.Id, Hull = hull, Amount = Percentages.WholeOf(hull) - unit.ConditionPercent
        };
}

/// <summary>Hull lost on a random unit of those that can deploy, never below <see cref="Least" />.</summary>
public sealed record DamageEffect(double Hull) : EncounterEffect
{
    /// <summary>The hull a unit keeps at least; one with less isn't hit.</summary>
    public const double Least = 0.4;

    /// <summary>The largest share of a hull an effect repairs or damages.</summary>
    public const double Most = 0.5;

    /// <inheritdoc />
    public override EncounterChange? Resolve(EncounterSituation situation, SeededRandom random)
    {
        var units = situation.FitUnits.Where(unit => unit.Condition > Least).ToList();
        if (units.Count == 0)
            return null;
        var hit = random.Pick(units);
        return RepairEffect.HullChange(hit, Math.Max(Least, hit.Condition - Hull));
    }
}

/// <summary>Items, or plain pieces of a chassis, for the stock.</summary>
/// <param name="Item">The item's key, or the chassis's.</param>
/// <param name="IsPiece">True for pieces of a chassis.</param>
/// <param name="Count">How many.</param>
public sealed record StockEffect(string Item, bool IsPiece, int Count) : EncounterEffect
{
    /// <summary>The most of them.</summary>
    public const int Most = 5;

    /// <inheritdoc />
    public override EncounterChange Resolve(EncounterSituation situation, SeededRandom random) =>
        new(IsPiece ? EncounterChangeKind.Piece : EncounterChangeKind.Item,
            $"{Formats.Signed(Count)} {situation.NameOf(Item)}{(IsPiece ? Count == 1 ? " Piece" : " Pieces" : "")}") { Id = Item, Amount = Count };
}

/// <summary>One more offer on the board, within a day; on the next board while a contract is accepted.</summary>
/// <param name="Employer">Who posts it, or null for anybody.</param>
public sealed record OfferEffect(string? Employer) : EncounterEffect
{
    /// <inheritdoc />
    public override EncounterChange Resolve(EncounterSituation situation, SeededRandom random) =>
        new(EncounterChangeKind.Offer, Employer != null && situation.Contracts.Faction(Employer) is { } faction ? $"New Offer from {faction.Label}" : "New Offer") { Id = Employer };
}

/// <summary>The front of the outfit's sector moves by a segment for its holder or its attacker; nothing without a front.</summary>
public sealed record FrontEffect(bool ForHolder) : EncounterEffect
{
    /// <inheritdoc />
    public override EncounterChange? Resolve(EncounterSituation situation, SeededRandom random)
    {
        if (situation.State is not { Contest: { } contest } state)
            return null;
        var side = ForHolder ? state.Holder : contest.By;
        return new EncounterChange(EncounterChangeKind.Front, $"Front +1 {side.Label}") { Id = state.Sector.Id, Side = side.Id, Amount = 1 };
    }
}

/// <summary>A flag set or cleared.</summary>
public sealed record FlagEffect(string Flag, bool Set) : EncounterEffect
{
    /// <inheritdoc />
    public override EncounterChange Resolve(EncounterSituation situation, SeededRandom random) =>
        new(Set ? EncounterChangeKind.SetFlag : EncounterChangeKind.ClearFlag, null) { Id = Flag };
}
