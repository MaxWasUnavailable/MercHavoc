using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Squads;

/// <summary>Why a unit can't join the squad as a lancemate.</summary>
public enum LancemateRefusal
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

    /// <summary>The squad has <see cref="Squad.MaxLancemates" /> lancemates.</summary>
    SquadFull
}

/// <summary>
///     The units an outfit fields as lancemates beside its selected unit, in the order they joined. A lancemate deploys
///     only while it can (<see cref="Refusal" />): it is still on the roster, it isn't the selected unit, it isn't in
///     work and it isn't a wreck.
/// </summary>
public sealed class Squad
{
    /// <summary>The most lancemates a squad fields beside the selected unit.</summary>
    public const int MaxLancemates = 3;

    private readonly List<int> _lancemates;

    /// <summary>An empty squad.</summary>
    public Squad() : this([])
    {
    }

    /// <summary>A squad with the units <paramref name="lancemates" /> as stored, in order.</summary>
    public Squad(IEnumerable<int> lancemates) => _lancemates = lancemates.Distinct().ToList();

    /// <summary>The ids of the units chosen as lancemates, in the order they joined.</summary>
    public IReadOnlyList<int> Lancemates => _lancemates;

    /// <summary>Why the unit <paramref name="unitId" /> can't deploy as a lancemate now, or <see cref="LancemateRefusal.None" />.</summary>
    public static LancemateRefusal Refusal(Company company, int unitId)
    {
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId);
        if (unit == null)
            return LancemateRefusal.NoSuchUnit;
        if (unit == company.SelectedUnit)
            return LancemateRefusal.SelectedUnit;
        return company.StateOf(unit).Readiness switch
        {
            UnitReadiness.InWork => LancemateRefusal.InWork,
            UnitReadiness.Wreck => LancemateRefusal.Wrecked,
            _ => LancemateRefusal.None
        };
    }

    /// <summary>Adds the unit <paramref name="unitId" /> as a lancemate if it can deploy and the squad has room; returns why not otherwise.</summary>
    public LancemateRefusal Add(Company company, int unitId)
    {
        var refusal = _lancemates.Contains(unitId) ? LancemateRefusal.AlreadyInSquad
            : _lancemates.Count >= MaxLancemates ? LancemateRefusal.SquadFull
            : Refusal(company, unitId);
        if (refusal == LancemateRefusal.None)
            _lancemates.Add(unitId);
        return refusal;
    }

    /// <summary>Takes the unit <paramref name="unitId" /> out of the squad; false if it wasn't in it.</summary>
    public bool Remove(int unitId) => _lancemates.Remove(unitId);

    /// <summary>Takes the units that are no longer on the roster (sold or lost) out of the squad; returns their ids.</summary>
    public IReadOnlyList<int> Prune(Company company)
    {
        var gone = _lancemates.Where(id => Refusal(company, id) == LancemateRefusal.NoSuchUnit).ToList();
        _lancemates.RemoveAll(gone.Contains);
        return gone;
    }

    /// <summary>The lancemates that deploy now, in squad order, at most <paramref name="maxSquadmates" /> of them (a contract's cap).</summary>
    public IReadOnlyList<UnitInstance> Deployable(Company company, int maxSquadmates = MaxLancemates) =>
        _lancemates.Where(id => Refusal(company, id) == LancemateRefusal.None).Take(maxSquadmates).Select(company.Unit).ToList();
}
