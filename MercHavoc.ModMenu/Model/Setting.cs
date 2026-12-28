using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using MercHavoc.Common.Logging;

namespace MercHavoc.ModMenu.Model;

/// <summary>How a setting is edited.</summary>
internal enum SettingKind
{
    /// <summary>On or off.</summary>
    Toggle,

    /// <summary>One of a few values.</summary>
    Choice,

    /// <summary>A number in a range.</summary>
    Slider,

    /// <summary>A number or a text, or any other value as its serialized text.</summary>
    Field,

    /// <summary>A key.</summary>
    Key,

    /// <summary>A key with modifier keys.</summary>
    Shortcut
}

/// <summary>
///     A setting of a mod, a BepInEx config entry: its texts, how it is edited, and changing it. A text that isn't a
///     value of the setting, or one it doesn't accept, leaves it as it is. A change goes through BepInEx, which saves
///     it and raises <c>SettingChanged</c>.
/// </summary>
internal sealed class Setting
{
    private const string EmptyLabel = "(empty)";
    private const string NotAllowed = "Not allowed";

    private readonly ConfigEntryBase _entry;
    private readonly ILogger _logger;
    private readonly IReadOnlyList<object?> _choices;

    public Setting(ConfigEntryBase entry, ILogger logger)
    {
        _entry = entry;
        _logger = logger;
        Tags = SettingTags.Of(entry.Description.Tags);
        Name = PlainText.Line(string.IsNullOrWhiteSpace(Tags.Name) ? SpacedName.Of(entry.Definition.Key) : Tags.Name);
        Section = PlainText.Line(entry.Definition.Section);
        Description = PlainText.Block(entry.Description.Description);
        Kind = KindOf(entry.SettingType, entry.Description.AcceptableValues, out var choices, out var range);
        Range = range;
        // A value that is none of the choices, as an enum's can be, is one more.
        _choices = Kind == SettingKind.Choice && !choices.Contains(entry.BoxedValue) ? [.. choices, entry.BoxedValue] : choices;
        ChoiceLabels = _choices.Select(Label).ToList();
    }

    /// <summary>The section it is in.</summary>
    public string Section { get; }

    /// <summary>Its name, the display name its tags give it or its key with spaces between the words.</summary>
    public string Name { get; }

    /// <summary>What it is for, as its mod says.</summary>
    public string Description { get; }

    /// <summary>What its tags say.</summary>
    public SettingTags Tags { get; }

    /// <summary>How it is edited.</summary>
    public SettingKind Kind { get; }

    /// <summary>The range of a <see cref="SettingKind.Slider" />.</summary>
    public SettingRange? Range { get; }

    /// <summary>The values of a <see cref="SettingKind.Choice" />.</summary>
    public IReadOnlyList<string> ChoiceLabels { get; }

    /// <summary>The index of the value of a <see cref="SettingKind.Choice" />, -1 if it is none of them.</summary>
    public int Choice => _choices.ToList().IndexOf(_entry.BoxedValue);

    /// <summary>True if a <see cref="SettingKind.Toggle" /> is on.</summary>
    public bool IsOn => _entry.BoxedValue is true;

    /// <summary>The number of a <see cref="SettingKind.Slider" />.</summary>
    public double Number => Convert.ToDouble(_entry.BoxedValue, CultureInfo.InvariantCulture);

    /// <summary>Its value as a text that <see cref="Set" /> takes.</summary>
    public string Text => TextOf(_entry.BoxedValue);

    /// <summary>The label of its default value.</summary>
    public string DefaultLabel => Label(_entry.DefaultValue);

    /// <summary>True if it has its default value.</summary>
    public bool IsDefault => Equals(_entry.BoxedValue, Default);

    // A mod's own acceptable values can throw.
    private object? Default
    {
        get
        {
            try
            {
                return _entry.Description.AcceptableValues is { } acceptable ? acceptable.Clamp(_entry.DefaultValue) : _entry.DefaultValue;
            }
            catch (Exception)
            {
                return _entry.DefaultValue;
            }
        }
    }

    /// <summary>True if the menu can change it, on the title screen or <paramref name="inGame" />.</summary>
    public bool CanChange(bool inGame) => !Tags.IsReadOnly && !(inGame && Tags.NotInGame);

    /// <summary>Sets the value <paramref name="text" /> stands for; returns why it can't, or null.</summary>
    public string? Set(string text)
    {
        if (Parse(text, out var value) is { } problem)
            return problem;
        if (Equals(value, _entry.BoxedValue))
            return null;
        if (value is string && !IsKept(value))
            return "Can't be saved";
        return IsAllowed(value) ? Apply(value) : Range?.ToString() ?? NotAllowed;
    }

    /// <summary>Sets the value at <paramref name="index" /> of <see cref="ChoiceLabels" />; returns why it can't, or null.</summary>
    public string? SetChoice(int index) => Apply(_choices[index]);

    /// <summary>Switches it on or off; returns why it can't, or null.</summary>
    public string? SetOn(bool on) => Apply(on);

    /// <summary>Sets its default value; returns why it can't, or null.</summary>
    public string? Reset() => Apply(Default);

    private string? Apply(object? value) => EntryChange.Apply(_entry, value, _logger);

    private bool IsAllowed(object? value)
    {
        try
        {
            return _entry.Description.AcceptableValues is not { } acceptable || acceptable.IsValid(value);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not check a value of [{_entry.Definition.Section}] {_entry.Definition.Key}", e);
            return false;
        }
    }

    // BepInEx's config file drops spaces around a text and reads some backslashes in it as escapes.
    private bool IsKept(object value) =>
        Equals(value, TomlTypeConverter.ConvertToValue(TomlTypeConverter.ConvertToString(value, _entry.SettingType).Trim(), _entry.SettingType));

    private string? Parse(string text, out object? value)
    {
        value = null;
        var type = _entry.SettingType;
        if (type == typeof(string) && !NeedsEscapes(_entry.BoxedValue))
        {
            value = text;
            return null;
        }

        if (IsWhole(type) || IsFraction(type))
            return ParseNumber(text.Trim(), type, out value);

        try
        {
            value = TomlTypeConverter.ConvertToValue(text.Trim(), type);
            return value == null ? "Not a value" : null;
        }
        catch (Exception)
        {
            return "Not a value";
        }
    }

    private static string? ParseNumber(string text, Type type, out object? value)
    {
        value = null;
        try
        {
            if (IsWhole(type))
            {
                if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole))
                    return "Not a whole number";
                value = Convert.ChangeType(whole, type, CultureInfo.InvariantCulture);
                return null;
            }

            // A decimal comma is taken as a point; the invariant culture would take it as a thousands separator.
            text = text.Replace(',', '.');
            if (type == typeof(decimal))
            {
                if (!decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact))
                    return "Not a number";
                value = exact;
                return null;
            }

            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || double.IsNaN(number) || double.IsInfinity(number))
                return "Not a number";
            if (type == typeof(float) && float.IsInfinity((float)number))
                return "Too large";
            value = type == typeof(float) ? (object)(float)number : number;
            return null;
        }
        catch (OverflowException)
        {
            return "Too large";
        }
    }

    private string TextOf(object? value)
    {
        if (value is string text && !NeedsEscapes(text))
            return text;
        try
        {
            return TomlTypeConverter.ConvertToString(value, _entry.SettingType) ?? "";
        }
        catch (Exception e)
        {
            _logger.Error($"Could not read [{_entry.Definition.Section}] {_entry.Definition.Key}", e);
            return "";
        }
    }

    private string Label(object? value)
    {
        if (Kind == SettingKind.Toggle && value is bool on)
            return on ? "On" : "Off";
        var label = PlainText.Line(TextOf(value));
        return label.Length > 0 ? label : EmptyLabel;
    }

    // A text with line breaks or other control characters is edited with BepInEx's escapes.
    private static bool NeedsEscapes(object? value) => value is string text && text.Any(char.IsControl);

    private static SettingKind KindOf(Type type, AcceptableValueBase? acceptable, out IReadOnlyList<object> choices, out SettingRange? range)
    {
        choices = [];
        range = null;
        if (Property(acceptable, typeof(AcceptableValueList<>), "AcceptableValues") is Array values)
        {
            choices = values.Cast<object>().ToList();
            return SettingKind.Choice;
        }

        switch (type.FullName)
        {
            case "UnityEngine.KeyCode":
                return SettingKind.Key;
            case "BepInEx.Configuration.KeyboardShortcut":
                return SettingKind.Shortcut;
        }

        if (type == typeof(bool))
            return SettingKind.Toggle;
        if (type.IsEnum && !type.IsDefined(typeof(FlagsAttribute), false))
        {
            choices = Enum.GetValues(type).Cast<object>().Distinct().ToList();
            return SettingKind.Choice;
        }

        if (!IsWhole(type) && !IsFraction(type))
            return SettingKind.Field;
        if (Property(acceptable, typeof(AcceptableValueRange<>), "MinValue") is { } min && Property(acceptable, typeof(AcceptableValueRange<>), "MaxValue") is { } max)
        {
            range = new SettingRange(min, max, IsWhole(type));
            return SettingKind.Slider;
        }

        return SettingKind.Field;
    }

    // A property of a generic base class of an acceptable values object, which can be of a class of the mod's own.
    private static object? Property(AcceptableValueBase? acceptable, Type definition, string name)
    {
        for (var type = acceptable?.GetType(); type != null; type = type.BaseType)
            if (type.IsGenericType && type.GetGenericTypeDefinition() == definition)
                return type.GetProperty(name)?.GetValue(acceptable);
        return null;
    }

    private static bool IsWhole(Type type) => !type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64;

    private static bool IsFraction(Type type) => Type.GetTypeCode(type) is TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
}
