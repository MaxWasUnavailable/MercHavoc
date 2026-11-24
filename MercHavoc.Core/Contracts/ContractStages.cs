using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>The stages of a staged contract (<see cref="Contract.IsStaged" />), played one after the other.</summary>
public static class ContractStages
{
    /// <summary>
    ///     What the HUD announces when <paramref name="stage" /> of <paramref name="objectives" /> starts: the notices its
    ///     objectives have, else its required objectives in one line, else its bonus ones; empty without such a stage.
    /// </summary>
    public static IReadOnlyList<string> Notices(IReadOnlyList<ContractObjective> objectives, int stage)
    {
        var started = objectives.Where(o => o.Stage == stage).ToList();
        var notices = started.Where(o => o.Notice != null).Select(o => o.Notice!).Distinct().ToList();
        if (notices.Count > 0)
            return notices;

        var named = started.Any(o => o.Required) ? started.Where(o => o.Required) : started;
        var line = string.Join(", ", ObjectiveSummary.Lines(named).Select(l => l.Text));
        return line == "" ? [] : [line];
    }
}
