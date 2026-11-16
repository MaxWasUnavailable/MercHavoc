using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Units;

/// <summary>A unit the outfit owns: one chassis with its own name, condition and loadout.</summary>
public sealed class UnitInstance
{
    /// <summary>Restores a unit from its parts.</summary>
    public UnitInstance(int id, string name, string chassis, double condition, UnitLoadout loadout)
    {
        Id = id;
        Name = name;
        Chassis = chassis;
        Condition = condition;
        Loadout = loadout;
    }

    /// <summary>The unit's number in its outfit, unique there.</summary>
    public int Id { get; }

    /// <summary>The unit's name.</summary>
    public string Name { get; }

    /// <summary>Identifier of the chassis.</summary>
    public string Chassis { get; }

    /// <summary>Structural integrity as a fraction of full, above 0 and at most 1.</summary>
    public double Condition { get; }

    /// <summary>What the unit has fitted. Fitted items belong to the unit, not to the outfit's stock.</summary>
    public UnitLoadout Loadout { get; internal set; }

    /// <summary>The unit numbered <paramref name="id" /> built from a starter unit.</summary>
    public static UnitInstance FromSpec(int id, UnitSpec spec) => new(id, spec.Name, spec.Chassis, spec.Condition, spec.Loadout);

    /// <inheritdoc />
    public override string ToString() => $"#{Id} {Name}";
}
