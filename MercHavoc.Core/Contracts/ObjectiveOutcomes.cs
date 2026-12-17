using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>The ids of the mission's objectives that are completed and that failed.</summary>
public sealed record ObjectiveOutcomes(IReadOnlyCollection<string> Completed, IReadOnlyCollection<string> Failed)
{
    /// <summary>True when <paramref name="objective" /> is completed, or is a bonus objective that failed.</summary>
    public bool Settled(ContractObjective objective) =>
        Completed.Contains(objective.Id) || !objective.Required && Failed.Contains(objective.Id);
}
