using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MercHavoc.DevTools.Dumps;

/// <summary>Writes content dumps as indented JSON under <c>BepInEx/config/MercHavoc/dumps/</c>.</summary>
internal static class DumpFile
{
    private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
    {
        NullValueHandling = NullValueHandling.Ignore,
        Converters = { new StringEnumConverter() }
    });

    /// <summary>Converts a plain (non-Unity) object graph to JSON, dropping null members.</summary>
    public static JToken ToToken(object value) => JToken.FromObject(value, Serializer);

    public static JArray ToArray(IEnumerable<object> values) => new(values.Select(ToToken));

    /// <summary>Name of a Unity object, or null when it is missing.</summary>
    public static string? NameOf(Object? o) => o == null ? null : o.name;

    /// <summary>
    ///     Writes <paramref name="sections" /> after a header (scene, game version and build, entry count) to
    ///     <c>&lt;name&gt;.json</c> and returns the command result line.
    /// </summary>
    public static string Write(string name, string entryLabel, int count, JObject sections)
    {
        var root = new JObject
        {
            ["scene"] = SceneManager.GetActiveScene().name,
            ["gameVersion"] = Application.version,
            ["build"] = Application.buildGUID,
            ["count"] = count
        };
        foreach (var property in sections.Properties().ToList())
            root.Add(property.Name, property.Value);

        Directory.CreateDirectory(DevToolsPaths.DumpDirectory);
        var path = Path.Combine(DevToolsPaths.DumpDirectory, $"{name}.json");
        File.WriteAllText(path, root.ToString(Formatting.Indented));
        return $"Wrote {count} {entryLabel} to {path}";
    }
}
