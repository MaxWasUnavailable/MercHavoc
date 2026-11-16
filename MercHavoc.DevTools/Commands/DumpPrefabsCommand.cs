using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.DevTools.Dumps;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

/// <summary>
///     Dumps every loaded prefab, and every root object of the open scenes, that carries a component of a given type,
///     with the serialized fields of all its game components (persistent UnityEvent listeners and animator clips
///     included) and its effect subtrees.
/// </summary>
internal sealed class DumpPrefabsCommand : ICommand
{
    public string Name => "dump-prefabs";

    public string Usage => "<component type> [name filter]";

    public string Description =>
        "Writes loaded prefabs and scene objects carrying the component type, with every game component's serialized fields, to dumps/prefabs-<type>.json.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
            throw new CommandException("Name a component type, e.g. DropPodHandler");

        var type = AppDomain.CurrentDomain.GetAssemblies()
                       .Select(a => a.GetType(args[0], false, true))
                       .FirstOrDefault(t => t != null && typeof(Component).IsAssignableFrom(t))
                   ?? throw new CommandException($"No component type '{args[0]}'");
        var filter = args.Count > 1 ? args[1] : null;

        var roots = Resources.FindObjectsOfTypeAll(type).OfType<Component>()
            .Select(c => c.transform.root.gameObject)
            .Where(go => !go.scene.IsValid() || go.scene.isLoaded)
            .Where(go => filter == null || go.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
            .Distinct()
            .OrderBy(go => go.name, StringComparer.Ordinal)
            .ToList();
        if (roots.Count == 0)
            throw new CommandException($"No loaded prefab or scene object carries a {type.Name}");

        var prefabs = new JArray(roots.Select(root =>
        {
            var dump = new PrefabDump(root, true);
            return new JObject
            {
                ["name"] = root.name,
                ["source"] = root.scene.IsValid() ? $"scene {root.scene.name}" : "prefab",
                ["nodes"] = dump.Nodes()
            };
        }));
        return DumpFile.Write($"prefabs-{type.Name}", "prefabs and scene objects", roots.Count, new JObject { ["prefabs"] = prefabs });
    }
}
