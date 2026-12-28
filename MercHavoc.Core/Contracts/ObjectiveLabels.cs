using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Contracts;

/// <summary>How a contract's objectives are labelled for the player.</summary>
public static class ObjectiveLabels
{
    /// <summary>
    ///     <paramref name="objectives" /> labelled as the mission HUD names them (<paramref name="hudName" /> by objective id,
    ///     null where the game has no name), else by their content labels. Objectives the HUD names alike keep their
    ///     content labels when those differ between them, so that distinct objectives read distinctly.
    /// </summary>
    public static IReadOnlyList<ContractObjective> AsOnTheHud(IReadOnlyList<ContractObjective> objectives, Func<string, string?> hudName)
    {
        var names = objectives.Select(o => hudName(o.Id) ?? o.Label).ToList();
        var ambiguous = new HashSet<string>(names
            .Select((name, i) => (Name: name, objectives[i].Label))
            .GroupBy(pair => pair.Name)
            .Where(group => group.Select(pair => pair.Label).Distinct().Count() > 1)
            .Select(group => group.Key));
        return objectives.Select((o, i) => ambiguous.Contains(names[i]) ? o : o with { Label = names[i] }).ToList();
    }

    /// <summary>
    ///     The label of <paramref name="objective" /> with the pieces it asks for: "Collect Materials (5 of 8)" for a share, whose
    ///     numbers stay on one line,
    ///     "Collect more materials ×3" for the pieces beyond it; the label alone for any other.
    /// </summary>
    public static string WithPieces(ContractObjective objective) => objective switch
    {
        { Share: { } share } => $"{objective.Label} ({share.Need}\u00A0of\u00A0{share.Count})",
        { Spec.Rest: { } rest } => Formats.Counted(objective.Label, rest.Pieces),
        _ => objective.Label
    };

    /// <summary>
    ///     <paramref name="objectives" /> with each label that repeats numbered in order ("Elimination 1", "Elimination 2"),
    ///     for lists that show every objective on a line of its own.
    /// </summary>
    public static IReadOnlyList<ContractObjective> Numbered(IReadOnlyList<ContractObjective> objectives)
    {
        var counts = objectives.GroupBy(o => o.Label).ToDictionary(g => g.Key, g => g.Count());
        var seen = new Dictionary<string, int>();
        return objectives.Select(o =>
        {
            if (counts[o.Label] == 1)
                return o;
            seen[o.Label] = seen.TryGetValue(o.Label, out var n) ? n + 1 : 1;
            return o with { Label = $"{o.Label} {seen[o.Label]}" };
        }).ToList();
    }
}
