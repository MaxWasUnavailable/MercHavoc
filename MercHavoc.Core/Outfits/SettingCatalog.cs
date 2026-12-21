using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Outfits;

/// <summary>The outfit settings content defines (<see cref="SettingsFile" />), in their file's order.</summary>
public sealed class SettingCatalog
{
    private readonly Dictionary<string, SettingDefinition> _byId;

    /// <summary>A catalog of <paramref name="definitions" />; the first of an id wins.</summary>
    public SettingCatalog(IEnumerable<SettingDefinition> definitions)
    {
        _byId = new Dictionary<string, SettingDefinition>(StringComparer.OrdinalIgnoreCase);
        var list = new List<SettingDefinition>();
        foreach (var definition in definitions.Where(definition => !_byId.ContainsKey(definition.Id)))
        {
            _byId.Add(definition.Id, definition);
            list.Add(definition);
        }

        Definitions = list;
    }

    /// <summary>A catalog without settings.</summary>
    public static SettingCatalog Empty { get; } = new([]);

    /// <summary>The settings, in their file's order.</summary>
    public IReadOnlyList<SettingDefinition> Definitions { get; }

    /// <summary>The setting <paramref name="id" />, or null.</summary>
    public SettingDefinition? Find(string id) => _byId.TryGetValue(id, out var definition) ? definition : null;

    /// <summary>Every setting at its default: a new outfit's settings.</summary>
    public OutfitSettings Defaults() => new(Definitions.Select(definition => new KeyValuePair<string, string>(definition.Id, definition.Default)));

    /// <summary>
    ///     Gives <paramref name="settings" /> the default of each setting it has no value of, or a value the setting no
    ///     longer takes. Values of settings the catalog doesn't define are kept.
    /// </summary>
    public void Complete(OutfitSettings settings)
    {
        foreach (var definition in Definitions)
            if (settings.Text(definition.Id) is not { } text || definition.Parse(text, out var value) != null || value != text)
                settings.Put(definition.Id, definition.Default);
    }

    /// <summary>
    ///     Sets the setting <paramref name="id" /> of <paramref name="settings" /> to <paramref name="text" />. Returns why it
    ///     can't, as a short line for the player, and changes nothing then; null once set.
    /// </summary>
    public string? Set(OutfitSettings settings, string id, string text)
    {
        if (Find(id) is not { } definition)
            return $"No setting '{id}'";
        if (definition.Parse(text, out var value) is { } problem)
            return problem;
        settings.Put(definition.Id, value);
        return null;
    }
}
