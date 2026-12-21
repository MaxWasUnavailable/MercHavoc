using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MercHavoc.Core.Outfits;

/// <summary>How an outfit setting is chosen.</summary>
public enum SettingKind
{
    /// <summary>A number in a range, in steps.</summary>
    Number,

    /// <summary>On or off.</summary>
    Toggle,

    /// <summary>One of a few choices.</summary>
    Choice
}

/// <summary>A choice of a <see cref="SettingKind.Choice" /> setting.</summary>
/// <param name="Id">The value stored for it.</param>
/// <param name="Label">Its name for the player.</param>
public sealed record SettingChoice(string Id, string Label);

/// <summary>
///     An outfit setting as content defines it: its id (which the rule reading it names), its label, how it is chosen and
///     its default. A value is kept as text: a number in invariant culture, <c>on</c> or <c>off</c>, or a choice's id.
/// </summary>
/// <param name="Id">The setting's id.</param>
/// <param name="Label">Its name for the player.</param>
/// <param name="Kind">How it is chosen.</param>
/// <param name="Default">The value of a new outfit, as text.</param>
/// <param name="Min">The lowest number of a <see cref="SettingKind.Number" />.</param>
/// <param name="Max">The highest number of a <see cref="SettingKind.Number" />.</param>
/// <param name="Step">The step between numbers of a <see cref="SettingKind.Number" />, from <paramref name="Min" />.</param>
/// <param name="Choices">The choices of a <see cref="SettingKind.Choice" />.</param>
/// <param name="Unit">The unit a number is shown with, such as "days"; empty for none.</param>
public sealed record SettingDefinition(
    string Id,
    string Label,
    SettingKind Kind,
    string Default,
    double Min = 0,
    double Max = 0,
    double Step = 1,
    IReadOnlyList<SettingChoice>? Choices = null,
    string Unit = "")
{
    private const string On = "on";
    private const string Off = "off";
    private const double Tolerance = 1e-9;

    /// <summary>The choices of a <see cref="SettingKind.Choice" />; empty for other kinds.</summary>
    public IReadOnlyList<SettingChoice> Choices { get; init; } = Choices ?? [];

    /// <summary>
    ///     Reads <paramref name="text" /> as a value of this setting into <paramref name="value" />, its stored form.
    ///     Returns why it isn't one, as a short line for the player, or null.
    /// </summary>
    public string? Parse(string text, out string value)
    {
        value = "";
        var trimmed = text.Trim();
        switch (Kind)
        {
            case SettingKind.Number:
                if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || double.IsNaN(number) ||
                    double.IsInfinity(number))
                    return "Not a number";
                if (number < Min - Tolerance || number > Max + Tolerance || !OnStep(number))
                    return $"{Format(Min)} to {Format(Max)}{(Step == 1 ? "" : $" in steps of {Format(Step)}")}";
                value = Format(number);
                return null;
            case SettingKind.Toggle:
                if (trimmed.Equals(On, StringComparison.OrdinalIgnoreCase) || trimmed.Equals("true", StringComparison.OrdinalIgnoreCase))
                    value = On;
                else if (trimmed.Equals(Off, StringComparison.OrdinalIgnoreCase) || trimmed.Equals("false", StringComparison.OrdinalIgnoreCase))
                    value = Off;
                else
                    return "On or off";
                return null;
            default:
                if (Choices.FirstOrDefault(choice => choice.Id.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) is not { } chosen)
                    return string.Join(", ", Choices.Select(choice => choice.Id));
                value = chosen.Id;
                return null;
        }
    }

    /// <summary>The value <paramref name="value" /> for the player: a number with its unit, On or Off, or a choice's label.</summary>
    public string Describe(string value) => Kind switch
    {
        SettingKind.Number => Unit == "" ? value : $"{value} {Unit}",
        SettingKind.Toggle => value == On ? "On" : "Off",
        _ => Choices.FirstOrDefault(choice => choice.Id == value)?.Label ?? value
    };

    /// <summary>
    ///     The value <paramref name="steps" /> steps on from <paramref name="value" />: a number moved by its step within
    ///     its range, a toggle switched, a choice moved through the choices, wrapping round.
    /// </summary>
    public string Next(string value, int steps = 1)
    {
        switch (Kind)
        {
            case SettingKind.Number:
                var number = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture) + steps * Step;
                return Format(Math.Max(Min, Math.Min(Max, number)));
            case SettingKind.Toggle:
                return Math.Abs(steps) % 2 == 0 ? value : value == On ? Off : On;
            default:
                var index = Choices.ToList().FindIndex(choice => choice.Id == value);
                return Choices[((index + steps) % Choices.Count + Choices.Count) % Choices.Count].Id;
        }
    }

    /// <summary>A number as a value is stored: invariant culture, without trailing zeros.</summary>
    public static string Format(double number) => number.ToString("0.#########", CultureInfo.InvariantCulture);

    internal static bool IsOn(string value) => value == On;

    private bool OnStep(double number)
    {
        var steps = (number - Min) / Step;
        return Math.Abs(steps - Math.Round(steps)) < 1e-6;
    }
}
