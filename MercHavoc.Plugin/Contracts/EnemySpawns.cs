using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using Units.ComponentSystem;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The loaded mission's enemies (<see cref="MissionEnemies" />, from which <see cref="EnemyForce.AreaSafe" /> decides):
///     the living enemy units (<see cref="EnemyUnits" />) and the spawners that keep bringing in enemies, each counted
///     while its object is active:
///     <list type="bullet">
///         <item>
///             an <see cref="AICommandSector" /> that can still respawn: its <c>SpawnNewUnitRoutine</c> tops it up while
///             <see cref="AICommandSector.CanSpawnUnits" /> and it has a spawn budget (<see cref="AICommandSector.SpawnPoints" />),
///             and as a coroutine it keeps running when the component is disabled;
///         </item>
///         <item>
///             an <see cref="AICommandWaves" /> with wave spawn areas, whatever its <c>_canSpawn</c>: the
///             <see cref="AICommand" /> switches waves on through <c>SetWaveCommand</c> as soon as sectors are lost and
///             starts <c>WaveRoutine</c> again after <c>OnDisable</c> stopped it, since a coroutine starts on a disabled
///             component;
///         </item>
///         <item>
///             a <see cref="Sector" /> that is enabled: its <c>Start</c>, which only runs on an enabled component, starts
///             its <c>CalculateCurrentSpawnPoints</c> refill every second, and nothing disables one afterwards;
///         </item>
///         <item>an enabled <see cref="E_Spawner" /> that is <see cref="E_Spawner.Active" /> (it spawns from <c>Update</c>);</item>
///         <item>the contract's force while it can still bring in enemies (<see cref="ForceDirector.Ongoing" />).</item>
///     </list>
///     Sectors and waves don't count while the contract's force replaces the map's spawning (<see cref="ForceDirector.ReplacesMapSpawning" />).
/// </summary>
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector.CanSpawnUnits))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector.SpawnPoints))]
[RequiresMember(typeof(AICommandWaves), nameof(AICommandWaves._spawnAreas))]
[RequiresMember(typeof(Sector), nameof(Sector.CalculateCurrentSpawnPoints))]
[RequiresMember(typeof(E_Spawner), nameof(E_Spawner.Active))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
internal static class EnemySpawns
{
    internal static void Initialize(ILogger logger)
    {
        if (!Features.IsEnabled(typeof(EnemySpawns)))
            logger.Warn("The mission's enemies can't be checked; the escape menu's Exit abandons every contract");
        DebugState.Register("enemy-spawns", () => Current() switch
        {
            { Ongoing: null } => "unknown",
            { Ongoing.Count: 0, Alive: var alive } => $"none arriving; {alive} alive",
            { Ongoing: var ongoing, Alive: var alive } => $"arriving: {string.Join(", ", ongoing)}; {alive} alive"
        });
    }

    /// <summary>
    ///     The loaded mission's spawners that keep bringing in enemies and its living enemy units, or unknown when they
    ///     can't be checked.
    /// </summary>
    public static MissionEnemies Current() =>
        Features.IsEnabled(typeof(EnemySpawns))
            ? new MissionEnemies(Spawners().Select(s => s.Name).Concat(ForceDirector.Ongoing()).ToList(), EnemyUnits.Living().Count())
            : MissionEnemies.Unknown;

    /// <summary>Deactivates the loaded mission's ongoing spawners, other than the contract's force, for testing; returns their names.</summary>
    public static IReadOnlyList<string> Stop()
    {
        var spawners = Spawners();
        foreach (var spawner in spawners)
            spawner.Object.SetActive(false);
        return spawners.Select(s => s.Name).ToList();
    }

    private static IReadOnlyList<(string Name, GameObject Object)> Spawners()
    {
        var budgeted = !ForceDirector.ReplacesMapSpawning;
        var sectors = Object.FindObjectsByType<AICommandSector>(FindObjectsSortMode.None)
            .Where(s => budgeted && s.CanSpawnUnits && s.SpawnPoints > 0)
            .Select(s => ($"sector '{s.name}'", s.gameObject));
        var waves = Object.FindObjectsByType<AICommandWaves>(FindObjectsSortMode.None)
            .Where(w => budgeted && w._spawnAreas != null && w._spawnAreas.Any(a => a != null))
            .Select(w => ($"waves '{w.name}'", w.gameObject));
        var refilling = Object.FindObjectsByType<Sector>(FindObjectsSortMode.None)
            .Where(s => s.isActiveAndEnabled)
            .Select(s => ($"sector '{s.name}'", s.gameObject));
        var timed = Object.FindObjectsByType<E_Spawner>(FindObjectsSortMode.None)
            .Where(s => s.isActiveAndEnabled && s.Active)
            .Select(s => ($"spawner '{s.name}'", s.gameObject));
        return sectors.Concat(waves).Concat(refilling).Concat(timed).ToList();
    }
}
