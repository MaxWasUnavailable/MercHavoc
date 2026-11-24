using System.Linq;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Requirements;
using UI.TacRadar;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Makes a mission fixture on the player's side of a copy of an enemy-side unit, before its components wake (the copy
///     stands under an inactive object). Its core is on the player's side, so its death is neither a kill nor salvage
///     (<see cref="Patches.CoreComponentPatch" />) and it is no enemy unit alive (<see cref="EnemyUnits" />). What would count
///     it as an enemy is removed: its elimination score (elimination objectives and the AI command's threat level), its
///     mission reward and its radar dot. Its hitboxes take no collision damage and it deals none.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._canTakeCollisionDamage))]
internal static class FixtureUnits
{
    /// <summary>Makes <paramref name="unit" /> a fixture; returns what changed sides, for the log.</summary>
    public static string Enlist(GameObject unit)
    {
        var flip = UnitFlip.ToPlayerSide(unit);
        var counted = unit.GetComponentsInChildren<EliminationScoringHandler>(true).Cast<Component>()
            .Concat(unit.GetComponentsInChildren<MissionRewardHandler>(true))
            .Concat(unit.GetComponentsInChildren<TacRadarMarker>(true));
        foreach (var component in counted.ToList())
            Object.DestroyImmediate(component);
        foreach (var hitbox in unit.GetComponentsInChildren<HitHandler>(true))
            hitbox._canTakeCollisionDamage = false;
        foreach (var collision in unit.GetComponentsInChildren<UnitCollisionDamageHandler>(true))
            collision.EnableCollisionDamage = false;
        return flip;
    }
}
