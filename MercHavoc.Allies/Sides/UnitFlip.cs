using Combat;
using UnityEngine;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     Puts an enemy-side game unit (a HIVE unit group, or any other hierarchy of the game's components) on the player's
///     side, with the projectiles, explosions and sub-munitions it spawns. Flip it before its components wake (an
///     instance under an inactive parent): the game's detectors read their layer masks in <c>Awake</c>. The flipped
///     templates of its prefabs stay under an inactive object at the scene's root until the scene unloads.
/// </summary>
public static class UnitFlip
{
    /// <summary>
    ///     Swaps the sides of <paramref name="root" /> and its prefabs (<see cref="SideFlip" />), then moves what is left on
    ///     an enemy-side layer to the player side's (HIVE units keep some parts on the player's layers, such as an APS
    ///     hitbox) and clears the player's side from the masks of its projectile templates, its beams and its own
    ///     explosions (a death or ammunition blast), which otherwise damage both sides; returns what changed, for the log.
    /// </summary>
    public static string ToPlayerSide(GameObject root)
    {
        var flip = new SideFlip($"{root.name} side templates");
        flip.Apply(root);
        var joined = SideFlip.JoinPlayerSide(root) + SideFlip.JoinPlayerSide(flip.Templates.gameObject);
        var spared = SideFlip.SparePlayerSide(flip.Templates.gameObject);
        foreach (var beam in root.GetComponentsInChildren<BeamWeaponHandler>(true))
            spared += SideFlip.SparePlayerSide(beam.gameObject);
        foreach (var explosion in root.GetComponentsInChildren<ExplosionHandler>(true))
            spared += SideFlip.SparePlayerSide(explosion.gameObject);
        return $"{flip.Describe()}; {joined} object(s) left on the enemy side joined, {spared} mask(s) spare the player's side";
    }
}
