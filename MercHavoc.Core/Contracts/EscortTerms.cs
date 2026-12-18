using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     What an escort objective escorts: <paramref name="Count" /> unarmed units of the variant <paramref name="Variant" /> on
///     the player's side, which follow the player's unit in file and are home within <see cref="EscortWalk.HomeRadius" /> of
///     <see cref="Destination" />, or drive the map's route as a <see cref="Column" /> to its end. The objective completes once <see cref="Needed" /> of them are home and fails once too few
///     are left to get there.
/// </summary>
/// <param name="Variant">The variant the units are built as, without their weapons.</param>
/// <param name="Count">How many units it escorts.</param>
/// <param name="To">Where they go: the extraction or the contract's site; null for the extraction.</param>
/// <param name="Need">How many of them home complete it; null for all of them.</param>
public sealed record EscortTerms(string Variant, int Count, ForcePlacement? To = null, int? Need = null)
{
    /// <summary>The most units an escort objective has.</summary>
    public const int MaxUnits = 4;

    /// <summary>
    ///     The escort objective whose units it counts instead of fielding its own, or null; its variant, count and destination
    ///     are that objective's.
    /// </summary>
    public string? Of { get; init; }

    /// <summary>
    ///     The work objective of its stage the units are stranded at until it is done, or null: they are fielded beside its
    ///     first spot and hold there, taking no orders, until it completes, then walk home.
    /// </summary>
    public string? Stranded { get; init; }

    /// <summary>The share of their full health the units start with (above 0, at most 1); null for full.</summary>
    public double? Hull { get; init; }

    /// <summary>
    ///     True when the units drive the map's route as a column (<see cref="EscortColumn" />) instead of following the player's
    ///     unit in file; they are home at the route's end.
    /// </summary>
    public bool Column { get; init; }

    /// <summary>Where the units go.</summary>
    [JsonIgnore]
    public ForcePlacement Destination => To ?? ObjectiveSpec.DefaultDelivery;

    /// <summary>How many of the units home complete it.</summary>
    [JsonIgnore]
    public int Needed => Need ?? Count;

    /// <summary>The health a unit of <paramref name="maxHealth" /> full starts with: its hull share, at least 1.</summary>
    public double StartHealth(double maxHealth) => Math.Max(1, maxHealth * (Hull ?? 1));

    /// <summary>
    ///     The templates of <paramref name="content" /> with an escort objective whose variant isn't among
    ///     <paramref name="variants" />, one problem per objective.
    /// </summary>
    public static IEnumerable<TemplateProblem> UnknownVariants(ContractContent content, IReadOnlyCollection<string> variants) =>
        from template in content.Templates
        from objective in template.Objectives
        where objective.Spec?.Escort is { Of: null } terms && !variants.Contains(terms.Variant)
        select new TemplateProblem(template, $"objective '{objective.Id}': no variant '{objective.Spec!.Escort!.Variant}'");
}
