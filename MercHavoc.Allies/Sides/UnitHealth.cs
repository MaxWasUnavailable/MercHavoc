using MercHavoc.Common.Requirements;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     Scales the health and armor of a spawned game unit's parts (<see cref="UnitComponent" />), and with them the health
///     its core counts (<see cref="CoreComponent" />).
/// </summary>
[Feature("game unit health")]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._structureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._armorValue))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentStructureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentArmorValue))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent.SetupCoreHealth))]
public static class UnitHealth
{
    /// <summary>Multiplies the health and armor of every part below <paramref name="root" />, an unharmed unit in the scene, by <paramref name="factor" />.</summary>
    public static void Scale(GameObject root, double factor)
    {
        if (factor == 1 || !Features.IsEnabled(typeof(UnitHealth)))
            return;
        foreach (var part in root.GetComponentsInChildren<UnitComponent>(true))
        {
            part._structureHealth *= (float)factor;
            part._armorValue *= (float)factor;
            part._currentStructureHealth = part._structureHealth;
            part._currentArmorValue = part._armorValue;
        }

        foreach (var core in root.GetComponentsInChildren<CoreComponent>(true))
            core.SetupCoreHealth();
    }
}
