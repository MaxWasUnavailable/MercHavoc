using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace MercHavoc.ModMenu.Model;

/// <summary>
///     What a setting's tags (<c>ConfigDescription.Tags</c>) say about it: the strings <c>Advanced</c>, <c>NotInGame</c>,
///     <c>ReadOnly</c> and <c>Hidden</c> (or <c>Unbrowsable</c>), and the members of an object whose class is named
///     <c>ConfigurationManagerAttributes</c>, the configuration managers' convention, read by name.
/// </summary>
internal sealed class SettingTags
{
    private const string AttributesName = "ConfigurationManagerAttributes";

    private SettingTags(IReadOnlyList<object> tags)
    {
        var attributes = tags.LastOrDefault(tag => tag.GetType().Name == AttributesName);
        IsHidden = Has(tags, "Hidden") || Has(tags, "Unbrowsable") || Member<bool>(attributes, "Browsable") == false;
        IsAdvanced = Has(tags, "Advanced") || Member<bool>(attributes, "IsAdvanced") == true;
        IsReadOnly = Has(tags, "ReadOnly") || Member<bool>(attributes, "ReadOnly") == true;
        NotInGame = Has(tags, "NotInGame") || Member<bool>(attributes, "NotInGame") == true;
        Order = Member<int>(attributes, "Order") ?? 0;
        Name = attributes == null ? null : Value(attributes, "DispName") as string;
    }

    /// <summary>True if the menu doesn't list it.</summary>
    public bool IsHidden { get; }

    /// <summary>True if it is listed only while the menu shows advanced settings.</summary>
    public bool IsAdvanced { get; }

    /// <summary>True if the menu shows it without changing it.</summary>
    public bool IsReadOnly { get; }

    /// <summary>True if it can be changed on the title screen only.</summary>
    public bool NotInGame { get; }

    /// <summary>Its place in its section, highest first.</summary>
    public int Order { get; }

    /// <summary>The name to show in place of its key, or null.</summary>
    public string? Name { get; }

    /// <summary>Reads <paramref name="tags" />.</summary>
    public static SettingTags Of(object?[]? tags) => new((tags ?? []).OfType<object>().ToList());

    private static bool Has(IEnumerable<object> tags, string name) => tags.OfType<string>().Any(tag => string.Equals(tag, name, StringComparison.OrdinalIgnoreCase));

    private static T? Member<T>(object? attributes, string name) where T : struct => attributes != null && Value(attributes, name) is T value ? value : null;

    // A member that throws counts as one that isn't there.
    private static object? Value(object attributes, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
        var type = attributes.GetType();
        try
        {
            return type.GetField(name, flags) is { } field ? field.GetValue(attributes) : type.GetProperty(name, flags)?.GetValue(attributes);
        }
        catch (TargetInvocationException)
        {
            return null;
        }
    }
}
