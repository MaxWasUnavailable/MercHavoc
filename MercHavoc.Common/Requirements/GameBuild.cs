using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MercHavoc.Common.Requirements;

/// <summary>Identifies the running game build.</summary>
public static class GameBuild
{
    private const string GuidKey = "build-guid=";

    /// <summary>The build GUID from the game's <c>boot.config</c>, or "unknown" if it can't be read.</summary>
    public static string Guid { get; } = ReadGuid();

    private static string ReadGuid()
    {
        try
        {
            var line = File.ReadLines(Path.Combine(Application.dataPath, "boot.config")).FirstOrDefault(l => l.StartsWith(GuidKey));
            return line?.Substring(GuidKey.Length).Trim() ?? "unknown";
        }
        catch (Exception)
        {
            return "unknown";
        }
    }
}
