using System;
using System.Collections.Generic;

namespace MercHavoc.Common.Orders;

/// <summary>How boldly a unit carries out its orders.</summary>
public enum Stance
{
    /// <summary>Chases opponents and closes in on them.</summary>
    Aggressive,

    /// <summary>Keeps its place or formation and returns fire at what comes into range.</summary>
    Defensive,

    /// <summary>Fights at its longest range, keeps out of the opponent's line of fire and falls back when hit hard.</summary>
    Evasive
}

/// <summary>Where a unit stands while it carries out an order.</summary>
public enum Footing
{
    /// <summary>Where the order has it: in formation, at its point, or closing in on its opponent with its squad.</summary>
    Ordered,

    /// <summary>Closing in on an opponent on its own, from the point it holds.</summary>
    Sortie,

    /// <summary>In its squad's arc round the opponent, from as far as all its weapons reach.</summary>
    Line,

    /// <summary>In its squad's arc round the opponent at its longest range, out of the opponent's line of fire.</summary>
    StandOff,

    /// <summary>By its leader or its point, as near to its longest range as that allows, out of the opponent's line of fire.</summary>
    Cover,

    /// <summary>Away from the opponent, out of its sight if there is such a place.</summary>
    FallBack
}

/// <summary>How a unit acts now: what it does, and where it stands for it.</summary>
public readonly record struct Conduct(AiOrder Drive, Footing Footing);

/// <summary>What a unit knows of its opponent.</summary>
/// <param name="Known">True if it knows of one.</param>
/// <param name="Seen">True if it sees it.</param>
/// <param name="FromPlace">The opponent's distance from the unit's leader, or from the point it holds.</param>
/// <param name="UnderHeavyFire">True while the unit is hit hard (<see cref="HeavyFire" />).</param>
public readonly record struct Contact(bool Known, bool Seen, float FromPlace, bool UnderHeavyFire);

/// <summary>
///     How a <see cref="Stance" /> changes the way an order is carried out: whether the unit leaves its place for an opponent, how
///     far it looks for one, and from how far it fights. A unit without a stance carries out its order as it is.
/// </summary>
public static class StanceRules
{
    /// <summary>How far from its leader or its point an opponent may be for an aggressive unit to leave its place for it.</summary>
    public const float ChaseDistance = 60f;

    // How much further an opponent may get before the unit gives up the chase.
    private const float ChaseSlack = 10f;

    // The part of a weapon's reach a unit fights at, so a target that moves stays in reach.
    private const float ReachFraction = 0.85f;

    // The part of its detection radius a defensive unit fights at, at most.
    private const float LineFraction = 0.75f;

    // How far within its detection radius an evasive unit keeps its opponent, so it doesn't lose sight of it.
    private const float SightMargin = 12f;

    /// <summary>
    ///     How a unit with <paramref name="stance" /> carries out <paramref name="order" /> in <paramref name="contact" /> with an
    ///     opponent, acting as in <paramref name="now" /> until then.
    /// </summary>
    public static Conduct Of(AiOrder order, Stance? stance, Contact contact, Conduct now)
    {
        var ordered = new Conduct(order, Footing.Ordered);
        switch (stance)
        {
            case Stance.Evasive when contact is { UnderHeavyFire: true, Known: true }:
                return new Conduct(order, Footing.FallBack);
            case Stance.Evasive when order == AiOrder.Engage:
                return new Conduct(order, Footing.StandOff);
            case Stance.Evasive:
                return contact.Seen || contact.Known && now.Footing is Footing.Cover or Footing.FallBack ? new Conduct(order, Footing.Cover) : ordered;
            case Stance.Defensive when order == AiOrder.Engage:
                return new Conduct(order, Footing.Line);
            case Stance.Aggressive when order != AiOrder.Engage:
                var chasing = now.Drive == AiOrder.Engage;
                var chases = (chasing ? contact.Known : contact.Seen) && InChase(contact.FromPlace, chasing);
                return chases ? new Conduct(AiOrder.Engage, order == AiOrder.Hold ? Footing.Sortie : Footing.Ordered) : ordered;
            default:
                return ordered;
        }
    }

    /// <summary>
    ///     True for an opponent <paramref name="fromPlace" /> away from an aggressive unit's leader or point that it leaves its place
    ///     for, or stays away for while it is <paramref name="chasing" /> one.
    /// </summary>
    public static bool InChase(float fromPlace, bool chasing) => fromPlace <= (chasing ? ChaseDistance + ChaseSlack : ChaseDistance);

    /// <summary>
    ///     How far a unit looks for an opponent: <paramref name="engageSearch" /> to attack one, unless it is defensive, else
    ///     its <paramref name="detection" /> radius.
    /// </summary>
    public static float SearchRadius(AiOrder order, Stance? stance, float detection, float engageSearch) =>
        order == AiOrder.Engage && stance != Stance.Defensive ? engageSearch : detection;

    /// <summary>
    ///     From how far a unit fights: <paramref name="distance" />, its behaviour's; for a defensive one as far as all its
    ///     weapons reach, if that is further; for an evasive one as far as its longest weapon reaches. Both stay within its
    ///     <paramref name="detection" /> radius.
    /// </summary>
    /// <param name="reaches">The reaches of the unit's weapons left to fire.</param>
    public static float EngageDistance(Stance? stance, float distance, float detection, IReadOnlyCollection<float> reaches)
    {
        var (shortest, longest) = (float.PositiveInfinity, 0f);
        foreach (var reach in reaches)
            (shortest, longest) = (Math.Min(shortest, reach), Math.Max(longest, reach));
        if (reaches.Count == 0)
            longest = float.PositiveInfinity;
        return stance switch
        {
            Stance.Defensive => Math.Max(distance, Math.Min(shortest * ReachFraction, detection * LineFraction)),
            Stance.Evasive => Math.Min(longest * ReachFraction, detection - SightMargin),
            _ => distance
        };
    }
}
