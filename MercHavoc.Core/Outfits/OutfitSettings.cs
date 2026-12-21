using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MercHavoc.Core.Outfits;

/// <summary>
///     An outfit's settings: a value per setting id, as text (<see cref="SettingDefinition" />), chosen at founding and
///     changed through <see cref="SettingCatalog.Set" />. The rule a setting belongs to reads it by its id.
/// </summary>
public sealed class OutfitSettings
{
    private readonly Dictionary<string, string> _values;

    /// <summary>Settings with <paramref name="values" />, by setting id; none without.</summary>
    public OutfitSettings(IEnumerable<KeyValuePair<string, string>>? values = null)
    {
        _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values ?? [])
            _values[value.Key] = value.Value;
    }

    /// <summary>The values by setting id, ordered by id.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Values => _values.OrderBy(value => value.Key, StringComparer.Ordinal).ToList();

    /// <summary>The value of <paramref name="id" /> as text, or null if the outfit has none.</summary>
    public string? Text(string id) => _values.TryGetValue(id, out var value) ? value : null;

    /// <summary>The number of the setting <paramref name="id" />.</summary>
    /// <exception cref="InvalidOperationException">The outfit has no such setting, or its value isn't a number.</exception>
    public double Number(string id) =>
        double.TryParse(Required(id), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new InvalidOperationException($"The outfit's setting '{id}' isn't a number.");

    /// <summary>The number of the setting <paramref name="id" />, rounded to a whole number.</summary>
    /// <exception cref="InvalidOperationException">The outfit has no such setting, or its value isn't a number.</exception>
    public int Whole(string id) => (int)Math.Round(Number(id), MidpointRounding.AwayFromZero);

    /// <summary>True if the toggle <paramref name="id" /> is on.</summary>
    /// <exception cref="InvalidOperationException">The outfit has no such setting.</exception>
    public bool IsOn(string id) => SettingDefinition.IsOn(Required(id));

    /// <summary>The id of the choice made for the setting <paramref name="id" />.</summary>
    /// <exception cref="InvalidOperationException">The outfit has no such setting.</exception>
    public string Choice(string id) => Required(id);

    internal void Put(string id, string value) => _values[id] = value;

    private string Required(string id) =>
        _values.TryGetValue(id, out var value) ? value : throw new InvalidOperationException($"The outfit has no setting '{id}'.");
}
