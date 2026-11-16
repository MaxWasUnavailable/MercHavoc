using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Squads;

/// <summary>How a lancemate came out of a mission.</summary>
/// <param name="UnitId">The unit.</param>
/// <param name="Destroyed">True if it was destroyed.</param>
/// <param name="Health">Health left as a fraction of full.</param>
/// <param name="Armor">Armor left as a fraction of full; 1 for a unit without armor.</param>
public sealed record LancemateOutcome(int UnitId, bool Destroyed, double Health, double Armor);

/// <summary>How the lancemates deployed in a mission came out of it, in squad order.</summary>
public sealed record SquadReport(IReadOnlyList<LancemateOutcome> Lancemates)
{
    /// <summary>The ids of the lancemates that were destroyed.</summary>
    public IEnumerable<int> Losses => Lancemates.Where(outcome => outcome.Destroyed).Select(outcome => outcome.UnitId);
}
