using System.Text.RegularExpressions;

namespace MercHavoc.Core.Scenarios;

/// <summary>The identifiers content files give their entries: lowercase letters and digits separated by single '-'.</summary>
internal static class ContentId
{
    /// <summary>The rule as a sentence ending, for error messages.</summary>
    public const string Rule = "the id must be lowercase letters and digits separated by single '-'";

    private static readonly Regex Valid = new(@"^[a-z0-9]+(-[a-z0-9]+)*\z");

    /// <summary>True if <paramref name="id" /> follows the rule.</summary>
    public static bool IsValid(string id) => Valid.IsMatch(id);
}
