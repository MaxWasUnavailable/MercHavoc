using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using MercHavoc.Common.Logging;

namespace MercHavoc.ModMenu.Model;

/// <summary>A mod's settings by section, in the order its mod made them, those of a section by their tags' order first.</summary>
internal sealed class ModSettings
{
    private readonly IReadOnlyList<Setting> _settings;

    private ModSettings(IReadOnlyList<Setting> settings) => _settings = settings;

    /// <summary>The settings of <paramref name="config" /> that aren't hidden; one that can't be read is logged and left out.</summary>
    public static ModSettings Of(ConfigFile? config, ILogger logger)
    {
        var settings = new List<Setting>();
        foreach (var entry in config == null ? [] : ((IDictionary<ConfigDefinition, ConfigEntryBase>)config).Values)
        {
            try
            {
                settings.Add(new Setting(entry, logger));
            }
            catch (Exception e)
            {
                logger.Error($"Could not read the setting [{entry.Definition.Section}] {entry.Definition.Key}", e);
            }
        }

        return new ModSettings(settings.Where(setting => !setting.Tags.IsHidden).ToList());
    }

    /// <summary>The sections with their settings, the advanced ones only if <paramref name="advanced" />.</summary>
    public IReadOnlyList<(string Name, IReadOnlyList<Setting> Settings)> Sections(bool advanced) =>
        _settings.Where(setting => advanced || !setting.Tags.IsAdvanced)
            .GroupBy(setting => setting.Section)
            .Select(section => (section.Key, (IReadOnlyList<Setting>)section.OrderByDescending(setting => setting.Tags.Order).ToList()))
            .ToList();

    /// <summary>
    ///     Gives every setting that <see cref="Sections" /> lists and that can be changed its default value; returns why one
    ///     couldn't be set, or null.
    /// </summary>
    public string? Reset(bool advanced, bool inGame) =>
        Sections(advanced).SelectMany(section => section.Settings)
            .Where(setting => setting.CanChange(inGame) && !setting.IsDefault)
            .Select(setting => setting.Reset())
            .ToList()
            .FirstOrDefault(problem => problem != null);
}
