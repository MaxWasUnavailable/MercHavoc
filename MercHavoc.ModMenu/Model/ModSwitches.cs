using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using MercHavoc.Common.Logging;

namespace MercHavoc.ModMenu.Model;

/// <summary>The switches mods have registered, kept by GUID in the menu's own config file.</summary>
internal sealed class ModSwitches(ConfigFile config, ILogger logger)
{
    private readonly Dictionary<string, ModSwitch> _switches = new();

    /// <summary>
    ///     Registers the switch of the mod <paramref name="guid" />, in place of one it registered before. A mod without a
    ///     state kept is on. The config file isn't written, so one that can't be doesn't fail the mod.
    /// </summary>
    public ModSwitch Register(string guid, Action load, Action unload, bool inGame)
    {
        var entry = Bind(guid);
        return _switches[guid] = new ModSwitch(guid, load, unload, inGame, () => entry.Value, on => EntryChange.Apply(entry, on, logger), logger);
    }

    private ConfigEntry<bool> Bind(string guid)
    {
        var saves = config.SaveOnConfigSet;
        config.SaveOnConfigSet = false;
        try
        {
            return config.Bind("Mods", guid, true, new ConfigDescription("Whether the mod is on.", null, "Hidden"));
        }
        finally
        {
            config.SaveOnConfigSet = saves;
        }
    }

    /// <summary>The switch of the mod <paramref name="guid" />, or null if it has none.</summary>
    public ModSwitch? Find(string? guid) => guid != null && _switches.TryGetValue(guid, out var found) ? found : null;
}
