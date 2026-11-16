using System.Collections.Generic;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Units;

/// <summary>A unit the outfit owns: one chassis with its own name, condition, section damage and loadout.</summary>
public sealed class UnitInstance
{
    /// <summary>Restores a unit from its parts; without <paramref name="sections" /> its weapon sections are intact.</summary>
    public UnitInstance(int id, string name, string chassis, double condition, UnitLoadout loadout, IReadOnlyList<SectionCondition>? sections = null,
        bool wrecked = false)
    {
        Id = id;
        Name = name;
        Chassis = chassis;
        Condition = condition;
        Loadout = loadout;
        Sections = sections ?? [];
        Wrecked = wrecked;
    }

    /// <summary>The unit's number in its outfit, unique there.</summary>
    public int Id { get; }

    /// <summary>The unit's name.</summary>
    public string Name { get; }

    /// <summary>Identifier of the chassis.</summary>
    public string Chassis { get; }

    /// <summary>Structural integrity as a fraction of full, above 0 and at most 1.</summary>
    public double Condition { get; internal set; }

    /// <summary>
    ///     True for a recovered wreck or a chassis assembled from salvage pieces: it can't deploy until it is repaired.
    /// </summary>
    public bool Wrecked { get; internal set; }

    /// <summary>The condition of the unit's damaged or destroyed weapon sections; a section not listed is intact.</summary>
    public IReadOnlyList<SectionCondition> Sections { get; internal set; }

    /// <summary>What the unit has fitted. Fitted items belong to the unit, not to the outfit's stock.</summary>
    public UnitLoadout Loadout { get; internal set; }

    /// <summary>The unit numbered <paramref name="id" /> built from a starter unit.</summary>
    public static UnitInstance FromSpec(int id, UnitSpec spec) => new(id, spec.Name, spec.Chassis, spec.Condition, spec.Loadout);

    /// <inheritdoc />
    public override string ToString() => $"#{Id} {Name}";
}
