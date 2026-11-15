using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.DevTools.Dumps;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class DumpVehiclesCommand : ICommand
{
    public string Name => "dump-vehicles";

    public string Usage => "";

    public string Description =>
        "Writes all loaded player vehicles (stats, mounts, colliders, hit handlers, prefab hierarchy) to dumps/vehicles.json.";

    public string Execute(IReadOnlyList<string> args)
    {
        var catalog = new ItemCatalog();
        var vehicles = catalog.Items.OfType<VehicleItemData>().ToList();
        if (vehicles.Count == 0)
            throw new CommandException("No vehicle items are loaded in this scene");

        var entries = new JArray(vehicles.Select(v => Describe(catalog, v)));
        return DumpFile.Write("vehicles", "vehicles", entries.Count, new JObject { ["vehicles"] = entries }) + catalog.ResearchNote;
    }

    private static JObject Describe(ItemCatalog catalog, VehicleItemData vehicle)
    {
        var entry = (JObject)DumpFile.ToToken(catalog.Describe(vehicle));
        if (vehicle.ItemPrefab == null)
            return entry;

        var prefab = new PrefabDump(vehicle.ItemPrefab);
        entry["layout"] = DumpFile.ToToken(new
        {
            rigidbodies = prefab.Components<Rigidbody2D>().Select(prefab.PathOf).ToArray(),
            moveControllers = prefab.Components<P_MoveController>().Select(c => $"{prefab.PathOf(c)} ({c.GetType().Name})").ToArray(),
            healthHandlers = prefab.Components<HealthHandler>().Select(prefab.PathOf).ToArray(),
            weaponMounts = prefab.Components<P_WeaponSpawner>()
                .OrderBy(s => s._weaponMountId)
                .Select(s => new { mountId = s._weaponMountId, path = prefab.PathOf(s) })
                .ToArray(),
            moduleMounts = prefab.Components<P_ModuleMountSpawner>()
                .OrderBy(s => s._groupId).ThenBy(s => s._slotId)
                .Select(s => new { groupId = s._groupId, slotId = s._slotId, path = prefab.PathOf(s) })
                .ToArray(),
            supportMounts = prefab.Components<P_SupportSpawner>()
                .OrderBy(s => s._supportMountId)
                .Select(s => new { mountId = s._supportMountId, path = prefab.PathOf(s) })
                .ToArray(),
            colliders = prefab.Components<Collider2D>()
                .Select(c => new
                {
                    path = prefab.PathOf(c),
                    type = c.GetType().Name,
                    layer = c.gameObject.layer,
                    isTrigger = c.isTrigger,
                    hitHandler = c.GetComponent<HitHandler>() != null
                })
                .ToArray(),
            unitComponents = prefab.Components<Units.ComponentSystem.UnitComponent>().Select(prefab.PathOf).ToArray(),
            omittedEffectNodes = prefab.OmittedEffectNodes
        });
        entry["prefabNodes"] = prefab.Nodes();
        return entry;
    }
}
