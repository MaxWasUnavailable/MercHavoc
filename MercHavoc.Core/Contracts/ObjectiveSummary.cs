using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A line of a contract's objective list: objectives of one label and kind merged.</summary>
/// <param name="Text">The label, followed by " ×n" when n objectives share it.</param>
/// <param name="Required">True for main objectives; false for bonus objectives.</param>
public sealed record ObjectiveLine(string Text, bool Required);

/// <summary>Objectives with the same label and kind merged into one line, in first-appearance order.</summary>
public static class ObjectiveSummary
{
    /// <summary>The merged lines for <paramref name="objectives" />.</summary>
    public static IReadOnlyList<ObjectiveLine> Lines(IEnumerable<ContractObjective> objectives) =>
        objectives
            .GroupBy(o => (o.Label, o.Required))
            .Select(g => new ObjectiveLine(g.Count() > 1 ? $"{g.Key.Label} ×{g.Count()}" : g.Key.Label, g.Key.Required))
            .ToList();
}
