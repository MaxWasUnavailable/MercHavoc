using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.DevTools.Dumps;
using Newtonsoft.Json.Linq;
using Units.ComponentSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MercHavoc.DevTools.Commands;

/// <summary>
///     Dumps the enemy spawn data (enemy types, unit group lists, unit groups) with each group prefab's component
///     layout, plus the units outside groups that are loaded right now: unit prefabs referenced by the current scene
///     and units placed in it. Mission scenes load their own unit groups, so the file is named after the scene.
/// </summary>
internal sealed class DumpEnemiesCommand : ICommand
{
    private static readonly Regex InstanceSuffix = new(@"(\s*\(\d+\)|_\d+)$");

    public string Name => "dump-enemies";

    public string Usage => "";

    public string Description =>
        "Writes enemy types, unit group lists, unit groups with their prefabs' component layout, and other loaded units to dumps/enemies-<scene>.json.";

    public string Execute(IReadOnlyList<string> args)
    {
        var groups = SortedAssets<UnitGroupData>();
        if (groups.Count == 0)
            throw new CommandException("No unit groups are loaded in this scene");

        var lists = SortedAssets<UnitGroupListData>();
        var enemyTypes = SortedAssets<EnemyTypeData>();
        var groupPrefabs = UniqueKeys(groups.Select(g => g.Prefab).Where(p => p != null).Distinct());
        var otherUnits = OtherUnits(groupPrefabs.Keys);

        var sections = new JObject
        {
            ["enemyTypes"] = DumpFile.ToArray(enemyTypes.Select(t => new
            {
                asset = t.name,
                property = t.EnemyTypeProperty == null ? null : t.EnemyTypeProperty.TypeName,
                spawnLists = Names(t.UnitGroupSpawnLists),
                waveSpawnLists = Names(t.UnitGroupWaveSpawnLists)
            })),
            ["groupLists"] = DumpFile.ToArray(lists.Select(l => new { asset = l.name, groups = Names(l.UnitGroups) })),
            ["groups"] = DumpFile.ToArray(groups.Select(g => new
            {
                name = g.UnitGroupName,
                asset = g.name,
                groupType = g.GroupType,
                unitCost = g.UnitCost,
                minThreatLevel = g.MinThreatLevel,
                maxThreatLevel = g.MaxThreatLevel,
                prefab = g.Prefab == null ? null : groupPrefabs[g.Prefab],
                lists = lists.Where(l => l.UnitGroups != null && l.UnitGroups.Contains(g)).Select(l => l.name).ToArray()
            })),
            ["groupPrefabs"] = new JArray(groupPrefabs
                .OrderBy(p => p.Value, StringComparer.Ordinal)
                .Select(p => DescribeUnitObject(p.Key, p.Value, null))),
            ["otherUnits"] = new JArray(otherUnits)
        };
        return DumpFile.Write($"enemies-{SceneManager.GetActiveScene().name}", $"unit groups ({groupPrefabs.Count} group prefabs, {otherUnits.Count} other units)",
            groups.Count, sections);
    }

    private static List<T> SortedAssets<T>() where T : UnityEngine.Object =>
        Resources.FindObjectsOfTypeAll<T>().OrderBy(a => a.name, StringComparer.Ordinal).ToList();

    private static string?[]? Names(IEnumerable<UnityEngine.Object>? assets) => assets?.Select(DumpFile.NameOf).ToArray();

    /// <summary>Unique key per object: its name, suffixed with the instance id when names collide.</summary>
    private static Dictionary<GameObject, string> UniqueKeys(IEnumerable<GameObject> objects)
    {
        var list = objects.ToList();
        return list.ToDictionary(
            o => o,
            o => list.Count(other => other.name == o.name) > 1 ? $"{o.name}#{o.GetInstanceID()}" : o.name);
    }

    /// <summary>
    ///     Units (objects carrying a <see cref="Unit" />, or a <see cref="CoreComponent" /> without one above it) that
    ///     are not part of a group prefab: prefab assets once each, scene instances once per name with a count.
    /// </summary>
    private static List<JObject> OtherUnits(ICollection<GameObject> groupPrefabs)
    {
        var activeScene = SceneManager.GetActiveScene();
        var units = Resources.FindObjectsOfTypeAll<Unit>().Select(u => u.gameObject)
            .Concat(Resources.FindObjectsOfTypeAll<CoreComponent>()
                .Where(c => c.GetComponentInParent<Unit>(true) == null)
                .Select(c => c.gameObject))
            .Where(go => !groupPrefabs.Contains(go.transform.root.gameObject))
            .Distinct()
            .ToList();

        var prefabs = units.Where(go => !go.scene.IsValid())
            .Select(go => (go, source: "prefab", instances: (int?)null));
        var placed = units.Where(go => go.scene == activeScene)
            .GroupBy(go => InstanceSuffix.Replace(go.name, ""))
            .Select(g => (go: g.OrderBy(o => o.name, StringComparer.Ordinal).First(), source: "scene", instances: (int?)g.Count()));

        return prefabs.Concat(placed)
            .Select(u => (u.go, u.source, u.instances, key: u.source == "scene" ? InstanceSuffix.Replace(u.go.name, "") : u.go.name))
            .OrderBy(u => u.key, StringComparer.Ordinal)
            .ThenBy(u => u.source, StringComparer.Ordinal)
            .Select(u => DescribeUnitObject(u.go, u.key, new { u.source, u.instances }))
            .ToList();
    }

    private static JObject DescribeUnitObject(GameObject root, string key, object? origin)
    {
        var prefab = new PrefabDump(root);
        var components = prefab.Components<UnitComponent>().ToList();
        var entry = (JObject)DumpFile.ToToken(new { key });
        if (origin != null)
            entry.Merge(DumpFile.ToToken(origin));

        entry.Merge(DumpFile.ToToken(new
        {
            units = prefab.Components<Unit>().Select(prefab.PathOf).ToArray(),
            cores = prefab.Components<CoreComponent>().Select(c => new
            {
                path = prefab.PathOf(c),
                coreName = c._coreName,
                essential = c._essentialComponents?.Count ?? 0
            }).ToArray(),
            unitComponents = components.Count,
            totalStructure = components.Sum(c => c._structureHealth),
            totalArmor = components.Sum(c => c._armorValue),
            healthHandlers = prefab.Components<HealthHandler>().Select(prefab.PathOf).ToArray(),
            omittedEffectNodes = prefab.OmittedEffectNodes
        }));
        entry["prefabNodes"] = prefab.Nodes();
        return entry;
    }
}
