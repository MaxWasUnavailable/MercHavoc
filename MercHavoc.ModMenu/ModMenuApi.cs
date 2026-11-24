using System;
using BepInEx;

namespace MercHavoc.ModMenu;

/// <summary>What other mods can call. Declare a soft <see cref="BepInDependency" /> on <see cref="ModMenuPlugin.Guid" />.</summary>
public static class ModMenuApi
{
    /// <summary>
    ///     Gives <paramref name="plugin" /> a switch in the menu. Call it from <c>Awake</c>; it returns whether the mod is on,
    ///     as the player left it, and calls neither action itself. Switching the mod calls <paramref name="load" /> or
    ///     <paramref name="unload" /> at once. If either throws, the choice applies from the next start.
    /// </summary>
    /// <param name="plugin">The mod.</param>
    /// <param name="load">Starts the mod after it was off.</param>
    /// <param name="unload">Stops the mod: its patches, objects and event subscriptions.</param>
    /// <param name="inGame">False if it can be switched on the title screen only.</param>
    /// <returns>True if the mod is on.</returns>
    public static bool RegisterSwitch(BaseUnityPlugin plugin, Action load, Action unload, bool inGame = true)
    {
        if (plugin == null)
            throw new ArgumentNullException(nameof(plugin));
        var switches = ModMenuPlugin.Switches ?? throw new InvalidOperationException($"{ModMenuPlugin.Guid} hasn't started; declare a soft dependency on it.");
        return switches.Register(plugin.Info.Metadata.GUID, load ?? throw new ArgumentNullException(nameof(load)), unload ?? throw new ArgumentNullException(nameof(unload)), inGame).IsOn;
    }
}
