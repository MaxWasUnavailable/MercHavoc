using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using Units.ComponentSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The loaded scene's living enemy units: every <see cref="CoreComponent" /> on the enemy layer whose death hasn't run
///     (<see cref="CoreComponent._onDeathInvoked" />). Neutral cores (on the default layer, such as beacons) don't count.
///     Classes using it declare that member too.
/// </summary>
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
internal static class EnemyUnits
{
    /// <summary>The layer of enemy units and their cores.</summary>
    public const int EnemyLayer = 9;

    /// <summary>The living enemy units in the loaded scenes; with <paramref name="inactive" /> also those on inactive objects.</summary>
    public static IEnumerable<CoreComponent> Living(bool inactive = false) =>
        Object.FindObjectsByType<CoreComponent>(inactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(c => !c._onDeathInvoked && c.gameObject.layer == EnemyLayer);
}
