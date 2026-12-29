using System.Collections.Generic;

namespace MercHavoc.Core.Worlds;

/// <summary>How the war over the sectors goes.</summary>
/// <param name="Moves">The weights of a front's weekly moves, from <see cref="Farthest" /> segments for the attacker to as many for the holder.</param>
/// <param name="Lean">What each sector between the two sides takes off the farthest move of the larger one and adds to the smaller one's.</param>
/// <param name="MinFronts">The fronts below which a new one opens every week.</param>
/// <param name="MaxFronts">The most fronts at a time; from <paramref name="MinFronts" /> on, a new one opens at even odds.</param>
/// <param name="Opening">The segments in the holder's hands as a front opens.</param>
/// <param name="Rest">The weeks nobody attacks a sector after a front there ended.</param>
/// <param name="Limit">The most sectors a holder holds and attacks together.</param>
/// <param name="Win">The segments a completed contract moves for the side it helped.</param>
public sealed record WarRules(IReadOnlyList<int> Moves, int Lean, int MinFronts, int MaxFronts, int Opening, int Rest, int Limit, int Win)
{
    /// <summary>The most segments a front moves in a week.</summary>
    public const int Farthest = 2;
}
