using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MercHavoc.Core.Items;

/// <summary>
///     A weapon's damage as the game's items state it: one number ("28"), a total with the number of its parts and what each
///     deals ("36 [12 x 3]", "40 [8*5]"), or damage per second ("150/s").
/// </summary>
public static class DamageText
{
    private const string Number = @"[0-9]+(?:\.[0-9]+)?";

    private static readonly Regex Form = new(
        $@"^(?<total>{Number})(?:(?<open>\s*\[\s*)(?<count>[0-9]+)(?<times>\s*[x*]\s*)(?<each>{Number})(?<close>\s*\]))?(?<rate>\s*/s)?$",
        RegexOptions.CultureInvariant);

    /// <summary>
    ///     <paramref name="text" /> in its form with every damage in it as <paramref name="scale" /> gives it, a total being the
    ///     sum of its parts. Null for a text of another form, or with a total its parts don't add up to.
    /// </summary>
    public static string? Scale(string? text, Func<double, double> scale)
    {
        var form = Form.Match(text ?? "");
        if (!form.Success)
            return null;

        var total = Read(form.Groups["total"]);
        if (!form.Groups["count"].Success)
            return Write(scale(total)) + form.Groups["rate"].Value;

        var count = Read(form.Groups["count"]);
        var each = Read(form.Groups["each"]);
        if (Math.Abs(count * each - total) > 0.01)
            return null;
        var scaled = scale(each);
        return $"{Write(count * scaled)}{form.Groups["open"].Value}{form.Groups["count"].Value}{form.Groups["times"].Value}{Write(scaled)}" +
               $"{form.Groups["close"].Value}{form.Groups["rate"].Value}";
    }

    private static double Read(Group number) => double.Parse(number.Value, CultureInfo.InvariantCulture);

    private static string Write(double number) => number.ToString("0.##", CultureInfo.InvariantCulture);
}
