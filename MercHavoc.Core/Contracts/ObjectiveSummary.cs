using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Contracts;

/// <summary>A line of a contract's objective list: objectives of one label, kind and stage merged.</summary>
/// <param name="Text">The label with its pieces (<see cref="ObjectiveLabels.WithPieces" />), followed by "×n" when n objectives share it; a count stays on the line of the word before it.</param>
/// <param name="Required">True for main objectives; false for bonus objectives.</param>
/// <param name="Stage">The stage they are played in.</param>
public sealed record ObjectiveLine(string Text, bool Required, int Stage = 1);

/// <summary>Objectives with the same label, kind and stage merged into one line, by stage and within one in first-appearance order.</summary>
public static class ObjectiveSummary
{
    /// <summary>The merged lines for <paramref name="objectives" />.</summary>
    public static IReadOnlyList<ObjectiveLine> Lines(IEnumerable<ContractObjective> objectives) =>
        objectives
            .GroupBy(o => (Label: ObjectiveLabels.WithPieces(o), o.Required, o.Stage))
            .OrderBy(g => g.Key.Stage)
            .Select(g => new ObjectiveLine(Formats.Counted(g.Key.Label, g.Count()).Replace(" ×", "\u00A0×"), g.Key.Required, g.Key.Stage))
            .ToList();
}
