using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>
///     Sections for a chassis without a section map: one per topmost arm transform (a name containing <c>ArmMount</c>
///     or <c>UpperArm</c>) that carries a weapon mount, each with <see cref="DefaultShare" /> of the vehicle's health and
///     armor and the given pass-through share. Arms are named <c>arm-left</c> and <c>arm-right</c> by side, others by
///     their transform name.
/// </summary>
public static class ArmDiscovery
{
    /// <summary>The share of the vehicle's health and armor a discovered arm gets.</summary>
    public const double DefaultShare = 0.25;

    private static readonly string[] ArmMarkers = ["ArmMount", "UpperArm"];

    /// <summary>The arm sections carrying the weapon mounts at <paramref name="mountPaths" />, in order of first mount.</summary>
    public static IReadOnlyList<SectionDefinition> Discover(IEnumerable<string> mountPaths, double passThrough = SectionDefinition.DefaultPassThrough)
    {
        var sections = new List<SectionDefinition>();
        foreach (var path in mountPaths)
        {
            var segments = TransformPath.Segments(path);
            var arm = Array.FindIndex(segments, IsArm);
            if (arm < 0)
                continue;

            var root = string.Join(TransformPath.Separator.ToString(), segments.Take(arm + 1));
            if (sections.Any(s => s.Root == root))
                continue;
            sections.Add(new SectionDefinition(UniqueName(NameOf(segments[arm]), sections), root, DefaultShare, DefaultShare, PassThrough: passThrough));
        }

        return sections;
    }

    private static bool IsArm(string segment) => ArmMarkers.Any(marker => segment.IndexOf(marker, StringComparison.Ordinal) >= 0);

    private static string NameOf(string segment) =>
        segment.IndexOf("Left", StringComparison.Ordinal) >= 0 ? "arm-left"
        : segment.IndexOf("Right", StringComparison.Ordinal) >= 0 ? "arm-right"
        : segment.ToLowerInvariant();

    private static string UniqueName(string name, IReadOnlyCollection<SectionDefinition> taken)
    {
        var candidate = name;
        for (var n = 2; taken.Any(s => s.Name == candidate); n++)
            candidate = $"{name}-{n}";
        return candidate;
    }
}
