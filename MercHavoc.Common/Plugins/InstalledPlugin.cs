namespace MercHavoc.Common.Plugins;

/// <summary>A BepInEx plugin found at startup. Its texts are the plugin author's and are shown as plain text only.</summary>
/// <param name="guid">Its GUID; null when only BepInEx's message about it is known.</param>
/// <param name="name">Its name.</param>
/// <param name="version">Its version, or empty when it isn't known.</param>
/// <param name="loaded">True if BepInEx loaded it.</param>
/// <param name="problem">BepInEx's message about it, or null.</param>
public sealed class InstalledPlugin(string? guid, string name, string version, bool loaded, string? problem)
{
    /// <summary>Its GUID; null when only BepInEx's message about it is known.</summary>
    public string? Guid { get; } = guid;

    /// <summary>Its name.</summary>
    public string Name { get; } = name;

    /// <summary>Its version, or empty when it isn't known.</summary>
    public string Version { get; } = version;

    /// <summary>True if BepInEx loaded it.</summary>
    public bool Loaded { get; } = loaded;

    /// <summary>BepInEx's message about it, or null.</summary>
    public string? Problem { get; } = problem;
}
