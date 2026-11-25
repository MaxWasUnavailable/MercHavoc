using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using Units.ComponentSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The loaded scene's living enemy units (<see cref="EnemyUnit" />): every <see cref="CoreComponent" /> on the enemy
///     layer whose death hasn't run (<see cref="CoreComponent._onDeathInvoked" />), and every enemy-side AI vehicle
///     (<see cref="AiVehicles" />) still in the fight. Neutral cores (on the default layer, such as beacons) don't count.
///     The vehicles are read from <see cref="AiVehicles" /> itself, so one counts whether or not <see cref="EnemyVehicles" />
///     registered it. Active cores are known from their <c>Awake</c> (<see cref="Patches.CoreComponentAwakePatch" />), since
///     searching a large map for them takes milliseconds. Classes using it declare
///     <see cref="CoreComponent._onDeathInvoked" /> too.
/// </summary>
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
internal static class EnemyUnits
{
    /// <summary>The layer of enemy units and their cores.</summary>
    public const int EnemyLayer = 9;

    private static readonly List<CoreComponent> Cores = [];

    /// <summary>Takes note of a core that came to life.</summary>
    public static void Add(CoreComponent core) => Cores.Add(core);

    /// <summary>The living enemy units of both kinds on active objects in the loaded scenes.</summary>
    public static IEnumerable<EnemyUnit> Living() =>
        LivingCores().Select(EnemyUnit.Of).Concat(LivingVehicles().Select(EnemyUnit.Of));

    /// <summary>The living enemy cores on active objects in the loaded scenes.</summary>
    public static IEnumerable<CoreComponent> LivingCores()
    {
        Cores.RemoveAll(c => c == null);
        return Cores.Where(c => c.gameObject.activeInHierarchy && Lives(c)).ToList();
    }

    /// <summary>The living enemy cores in the loaded scenes, those on inactive objects included; searches the scenes.</summary>
    public static IEnumerable<CoreComponent> AllLivingCores() =>
        Object.FindObjectsByType<CoreComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(Lives);

    private static bool Lives(CoreComponent core) => !core._onDeathInvoked && core.gameObject.layer == EnemyLayer;

    /// <summary>The enemy-side AI vehicles on active objects that are still in the fight (<see cref="Fighting" />).</summary>
    public static IEnumerable<AiVehicle> LivingVehicles() =>
        AiVehicles.OnSide(UnitSide.Enemy).Where(v => v.gameObject.activeInHierarchy && Fighting(v));

    /// <summary>The living enemy units of both kinds on active objects under <paramref name="root" />, itself included.</summary>
    public static IEnumerable<EnemyUnit> In(GameObject root) =>
        root.GetComponentsInChildren<CoreComponent>().Where(c => !c._onDeathInvoked).Select(EnemyUnit.Of)
            .Concat(root.GetComponentsInChildren<AiVehicle>().Where(v => v.Side == UnitSide.Enemy && Fighting(v)).Select(EnemyUnit.Of));

    /// <summary>
    ///     True while <paramref name="vehicle" /> is in the fight: until its health's <c>OnDeath</c> has run
    ///     (<see cref="AiVehicle.IsDestroyed" />), and unless it was stood down, which leaves it unable to be destroyed.
    /// </summary>
    public static bool Fighting(AiVehicle vehicle) => !vehicle.IsDestroyed && !vehicle.IsStoodDown;
}
