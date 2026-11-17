using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Squads;

/// <summary>Why a unit can't join the squad as a squadmate.</summary>
public enum SquadmateRefusal
{
    /// <summary>It can.</summary>
    None,

    /// <summary>The outfit has no such unit.</summary>
    NoSuchUnit,

    /// <summary>It is the selected unit, which deploys as the main unit.</summary>
    SelectedUnit,

    /// <summary>It is in work on the timeline.</summary>
    InWork,

    /// <summary>It is a wreck waiting for repair.</summary>
    Wrecked,

    /// <summary>It is already in the squad.</summary>
    AlreadyInSquad,

    /// <summary>The squad has <see cref="Squad.MaxSquadmates" /> squadmates.</summary>
    SquadFull
}

/// <summary>
///     The units an outfit fields as squadmates beside its selected unit, in the order they joined. A squadmate deploys
///     only while it can (<see cref="Refusal" />): it is still on the roster, it isn't the selected unit, it isn't in
///     work and it isn't a wreck.
/// </summary>
public sealed class Squad
{
    /// <summary>The most squadmates a squad fields beside the selected unit.</summary>
    public const int MaxSquadmates = 3;

    private readonly List<int> _squadmates;

    /// <summary>An empty squad.</summary>
    public Squad() : this([])
    {
    }

    /// <summary>A squad with the units <paramref name="squadmates" /> as stored, in order.</summary>
    public Squad(IEnumerable<int> squadmates) => _squadmates = squadmates.Distinct().ToList();

    /// <summary>The ids of the units chosen as squadmates, in the order they joined.</summary>
    public IReadOnlyList<int> Squadmates => _squadmates;

    /// <summary>Why the unit <paramref name="unitId" /> can't deploy as a squadmate now, or <see cref="SquadmateRefusal.None" />.</summary>
    public static SquadmateRefusal Refusal(Company company, int unitId)
    {
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId);
        if (unit == null)
            return SquadmateRefusal.NoSuchUnit;
        if (unit == company.SelectedUnit)
            return SquadmateRefusal.SelectedUnit;
        return company.StateOf(unit).Readiness switch
        {
            UnitReadiness.InWork => SquadmateRefusal.InWork,
            UnitReadiness.Wreck => SquadmateRefusal.Wrecked,
            _ => SquadmateRefusal.None
        };
    }

    /// <summary>Adds the unit <paramref name="unitId" /> as a squadmate if it can deploy and the squad has room; returns why not otherwise.</summary>
    public SquadmateRefusal Add(Company company, int unitId)
    {
        var refusal = _squadmates.Contains(unitId) ? SquadmateRefusal.AlreadyInSquad
            : _squadmates.Count >= MaxSquadmates ? SquadmateRefusal.SquadFull
            : Refusal(company, unitId);
        if (refusal == SquadmateRefusal.None)
            _squadmates.Add(unitId);
        return refusal;
    }

    /// <summary>Takes the unit <paramref name="unitId" /> out of the squad; false if it wasn't in it.</summary>
    public bool Remove(int unitId) => _squadmates.Remove(unitId);

    /// <summary>Takes the units that are no longer on the roster (sold or lost) out of the squad; returns their ids.</summary>
    public IReadOnlyList<int> Prune(Company company)
    {
        var gone = _squadmates.Where(id => Refusal(company, id) == SquadmateRefusal.NoSuchUnit).ToList();
        _squadmates.RemoveAll(gone.Contains);
        return gone;
    }

    /// <summary>The squadmates that deploy now, in squad order, at most <paramref name="maxSquadmates" /> of them (a contract's cap).</summary>
    public IReadOnlyList<UnitInstance> Deployable(Company company, int maxSquadmates = MaxSquadmates) =>
        _squadmates.Where(id => Refusal(company, id) == SquadmateRefusal.None).Take(maxSquadmates).Select(company.Unit).ToList();
}
