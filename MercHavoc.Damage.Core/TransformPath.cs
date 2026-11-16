using System;

namespace MercHavoc.Damage.Core;

/// <summary>Slash-separated transform paths, such as <c>Body/LowerBody/Torso/Arms/ArmMount_Left</c>.</summary>
public static class TransformPath
{
    /// <summary>The separator between transform names.</summary>
    public const char Separator = '/';

    /// <summary>True if the last segments of <paramref name="path" /> are exactly the segments of <paramref name="suffix" />.</summary>
    public static bool EndsWith(string path, string suffix)
    {
        var pathSegments = Segments(path);
        var suffixSegments = Segments(suffix);
        if (suffixSegments.Length == 0 || suffixSegments.Length > pathSegments.Length)
            return false;

        var offset = pathSegments.Length - suffixSegments.Length;
        for (var i = 0; i < suffixSegments.Length; i++)
            if (!string.Equals(pathSegments[offset + i], suffixSegments[i], StringComparison.Ordinal))
                return false;
        return true;
    }

    internal static string[] Segments(string path) => path.Split([Separator], StringSplitOptions.RemoveEmptyEntries);
}
