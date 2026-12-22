using System;
using System.Collections.Generic;

namespace MercHavoc.Core.Bases;

/// <summary>
///     What an entry of the outfit's base does while it is fitted. Each kind is a record whose parameters are its fields in
///     the content file (<see cref="BaseFile" />), listed in <see cref="Kinds" />; the rule it belongs to reads it with
///     <see cref="OutfitBase.Effects{T}" />.
/// </summary>
public abstract record BaseEffect
{
    /// <summary>The kinds content can use, by the name in an effect's <c>kind</c>.</summary>
    internal static readonly IReadOnlyDictionary<string, Type> Kinds = new Dictionary<string, Type>
    {
        ["squad"] = typeof(SquadEffect),
        ["berths"] = typeof(BerthsEffect),
        ["fireMission"] = typeof(FireMissionEffect),
        ["intel"] = typeof(IntelEffect),
        ["marketOffers"] = typeof(MarketOffersEffect),
        ["marketRestock"] = typeof(MarketRestockEffect)
    };

    /// <summary>A line for the player.</summary>
    public abstract string Describe();

    /// <summary>What is wrong with the fields content gave it.</summary>
    internal abstract IEnumerable<string> Problems();
}
