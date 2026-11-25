using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using Units.ComponentSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The guns of a contract's protect objectives (<see cref="ProtectTerms.Guns" />): copies of the map's own Pylon-PL, a
///     turret of its "Destroy Turret" objectives, placed as the mission scene is loaded, cold (<see cref="SiteGun" />) and on
///     the player's side (<see cref="FixtureUnits" />), and switched on as their objective activates. From then on they find
///     and fire at enemy-side units, whose perception finds them, as the game's own pylons do the player's.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._currentHealth))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._maxHealth))]
internal static class SiteGuns
{
    // How the scenes name the unit the guns are copies of.
    private const string Model = "Unit_Industrial_Pylon-PL";

    /// <summary>The radius of a gun's body.</summary>
    public const float BodyRadius = 2f;

    /// <summary>Where the guns standing in the loaded scene are.</summary>
    public static IEnumerable<Vector2> Spots() => All().Where(g => g.gameObject.activeInHierarchy).Select(g => (Vector2)g.transform.position);

    /// <summary>Places the guns of <paramref name="contract" />'s objectives in its loaded mission scene.</summary>
    /// <exception cref="InvalidOperationException">The scene has nothing to copy or no bounds.</exception>
    public static void Place(Contract contract)
    {
        var guns = contract.Objectives.SelectMany(o => (o.Spec?.Protect?.Guns ?? []).Select(at => (o.Id, At: at))).ToList();
        if (guns.Count == 0)
            return;
        if (MapBounds.Current is not { } map)
            throw new InvalidOperationException("The scene has no camera bounds.");
        var models = Object.FindObjectsByType<CoreComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.gameObject.layer == UnitSides.EnemyLayer && c.name.StartsWith(Model, StringComparison.Ordinal))
            .ToList();
        var model = models.FirstOrDefault();
        if (model == null)
            throw new InvalidOperationException($"The scene has no {Model} to copy.");

        var holder = new GameObject("MercHavoc site gun holder");
        holder.SetActive(false);
        try
        {
            foreach (var (objective, at) in guns)
            {
                var spot = at.On(map, TurnedMap.IsTurned);
                // The graphs have the map's own pylons as obstacles, so their spots aren't walkable.
                if (!GroundSpots.Walkable(new Vector2(spot.X, spot.Y)) && !models.Any(m => Vector2.Distance(m.transform.position, new Vector2(spot.X, spot.Y)) <= BodyRadius))
                    MercHavocPlugin.Log.Warn($"Objective '{objective}': its gun at ({at.X:0}, {at.Y:0}) doesn't stand on the map's ground");
                var gun = Object.Instantiate(model.gameObject, new Vector2(spot.X, spot.Y), model.transform.rotation, holder.transform);
                gun.name = "MercHavoc site gun";
                gun.SetActive(true);
                FixtureUnits.Enlist(gun);
                gun.AddComponent<SiteGun>().Cool(objective);
                gun.transform.SetParent(null, true);
            }
        }
        finally
        {
            Object.Destroy(holder);
        }

        MercHavocPlugin.Log.Info($"Contract '{contract.Name}': {guns.Count} gun(s) stand cold: {string.Join("; ", All().Select(Describe))}");
    }

    /// <summary>Switches the guns of <paramref name="objective" /> on.</summary>
    public static void SwitchOn(string objective)
    {
        var guns = All().Where(g => g.Objective == objective && !g.IsOn).ToList();
        foreach (var gun in guns)
            gun.SwitchOn();
        if (guns.Count > 0)
            MercHavocPlugin.Log.Info($"Objective '{objective}': switched {guns.Count} gun(s) on");
    }

    /// <summary>The guns in the loaded scene with their state and health.</summary>
    public static string Status()
    {
        var guns = All();
        return guns.Count == 0 ? "none" : string.Join("; ", guns.Select(Describe));
    }

    private static IReadOnlyList<SiteGun> All() => Object.FindObjectsByType<SiteGun>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);

    private static string Describe(SiteGun gun)
    {
        var at = gun.transform.position;
        var core = gun.GetComponentInChildren<CoreComponent>(true);
        var state = core == null || core._onDeathInvoked || !gun.gameObject.activeInHierarchy ? "destroyed"
            : $"{(gun.IsOn ? "on" : "cold")} {core._currentHealth:0}/{core._maxHealth:0}";
        return $"{state} at ({at.x:0}, {at.y:0})";
    }
}
