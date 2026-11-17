using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Squads;

/// <summary>Why a unit can't deploy.</summary>
public enum DeployRefusal
{
    /// <summary>It can.</summary>
    None,

    /// <summary>The outfit has no such unit.</summary>
    NoSuchUnit,

    /// <summary>It is in work on the timeline.</summary>
    InWork,

    /// <summary>It is a wreck waiting for repair.</summary>
    Wrecked
}

/// <summary>
///     A squad of the outfit's units: the main unit the player controls and the squadmates beside it, in slot order. The
///     outfit keeps the last one it deployed, which the next squad selection starts from.
/// </summary>
public sealed class Squad
{
    /// <summary>A squad of <paramref name="main" /> (null for none) and <paramref name="squadmates" />, each unit once.</summary>
    public Squad(int? main, IEnumerable<int> squadmates)
    {
        Main = main;
        Squadmates = squadmates.Distinct().Where(id => id != main).ToList();
    }

    /// <summary>A squad without units.</summary>
    public static Squad Empty { get; } = new(null, []);

    /// <summary>The id of the unit the player controls, or null.</summary>
    public int? Main { get; }

    /// <summary>The ids of the squadmates, in slot order.</summary>
    public IReadOnlyList<int> Squadmates { get; }

    /// <summary>The ids of every unit in the squad, the main unit first.</summary>
    public IEnumerable<int> Units => Main is { } main ? Squadmates.Prepend(main) : Squadmates;

    /// <summary>Why the unit <paramref name="unitId" /> can't deploy now, or <see cref="DeployRefusal.None" />.</summary>
    public static DeployRefusal Refusal(Company company, int unitId)
    {
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId);
        if (unit == null)
            return DeployRefusal.NoSuchUnit;
        return company.StateOf(unit).Readiness switch
        {
            UnitReadiness.InWork => DeployRefusal.InWork,
            UnitReadiness.Wreck => DeployRefusal.Wrecked,
            _ => DeployRefusal.None
        };
    }

    /// <summary>This squad without the units that are no longer on <paramref name="company" />'s roster (sold or lost).</summary>
    public Squad OnRoster(Company company)
    {
        bool OnRoster(int id) => company.Units.Any(u => u.Id == id);
        return new Squad(Main is { } main && OnRoster(main) ? main : null, Squadmates.Where(OnRoster));
    }
}
