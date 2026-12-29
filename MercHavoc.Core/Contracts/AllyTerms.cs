using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>The employer's own troops a frontline template's contracts field beside the outfit.</summary>
/// <param name="Share">Their share of the difficulty's force budget (<see cref="Forces.ForceBudget" />).</param>
/// <param name="Count">How many vehicles they are.</param>
/// <param name="Way">
///     The names of the template's points they take: they start at the first and drive to each other one once the stage of
///     its place in the list has begun, the second with stage 1.
/// </param>
public sealed record AllyTerms(double Share, IntRange Count, IReadOnlyList<string> Way)
{
    /// <summary>The most vehicles they can be.</summary>
    public const int MaxCount = 4;
}

/// <summary>The employer's own troops fighting beside the outfit in a contract.</summary>
/// <param name="Variants">The unit variant of each vehicle.</param>
/// <param name="Way">The names of the contract's points they take (<see cref="AllyTerms.Way" />).</param>
public sealed record ContractAllies(IReadOnlyList<string> Variants, IReadOnlyList<string> Way)
{
    /// <summary>What a contract that has them is marked with for the player.</summary>
    public const string Label = "Allied Support";

    /// <summary>How many they are, for the player.</summary>
    [JsonIgnore]
    public string Size => $"{Variants.Count} vehicle{(Variants.Count == 1 ? "" : "s")}";

    /// <summary>How many lost vehicles leave fewer than half of them.</summary>
    [JsonIgnore]
    public int LossesBelowHalf => Variants.Count / 2 + 1;

    /// <summary>The index in <see cref="Way" /> of the farthest point they drive to in <paramref name="stage" />.</summary>
    public int FarthestIn(int stage) => Math.Min(stage, Way.Count - 1);
}
