using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>The ids of the mission's objectives that are completed and that failed.</summary>
public sealed record ObjectiveOutcomes(IReadOnlyCollection<string> Completed, IReadOnlyCollection<string> Failed);
