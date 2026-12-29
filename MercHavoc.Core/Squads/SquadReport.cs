using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Squads;

/// <summary>How a squadmate came out of a mission.</summary>
/// <param name="UnitId">The unit.</param>
/// <param name="Destroyed">True if it was destroyed.</param>
/// <param name="Health">Health left as a fraction of full.</param>
/// <param name="Armor">Armor left as a fraction of full; 1 for a unit without armor.</param>
/// <param name="Pilot">The id of the pilot who flew it, or null for the base crew.</param>
public sealed record SquadmateOutcome(int UnitId, bool Destroyed, double Health, double Armor, int? Pilot = null);

/// <summary>How the squadmates deployed in a mission came out of it, in squad order.</summary>
public sealed record SquadReport(IReadOnlyList<SquadmateOutcome> Squadmates)
{
    /// <summary>The ids of the squadmates that were destroyed.</summary>
    public IEnumerable<int> Losses => Squadmates.Where(outcome => outcome.Destroyed).Select(outcome => outcome.UnitId);
}
