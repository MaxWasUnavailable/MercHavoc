using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc variants</c> subcommand: the shipped variants and starting scenarios checked against the game's own
///     items alone, without JSON-modded ones, and the shipped traits; the trait file's problems; and the vanilla chassis
///     no variant is built on.
/// </summary>
internal static class VariantReport
{
    public const string Usage = "variants";

    /// <summary>Reports the variant and scenario problems against vanilla content and the vanilla chassis without a variant.</summary>
    public static string Run()
    {
        var content = GameContent.Catalog(vanillaOnly: true);
        if (content.Count == 0)
            throw new CommandException("The game's items aren't loaded yet");

        var variants = UnitVariants.Parsed.Checked(content, UnitTraits.Book);
        var chassis = GameContent.VanillaChassis();
        var uncovered = new HashSet<string>(variants.WithoutVariants(chassis.Select(vehicle => vehicle.UnlockGuid)));
        var lines = new List<string>
        {
            $"Against vanilla content: {variants.All.Count} of {UnitVariants.Parsed.All.Count} variant(s) pass their check; " +
            $"{chassis.Count - uncovered.Count} of {chassis.Count} vanilla chassis have a variant"
        };
        lines.AddRange(UnitTraits.Book.Errors.Select(error => $"  problem: {UnitTraits.FileName}: {error}"));
        lines.AddRange(variants.Errors.Select(error => $"  problem: {error}"));
        lines.AddRange(chassis.Where(vehicle => uncovered.Contains(vehicle.UnlockGuid))
            .Select(vehicle => $"  without a variant: {GameItems.DisplayName(vehicle)} | {vehicle.UnlockGuid}"));
        lines.Add("Starting scenarios against vanilla content:");
        lines.AddRange(StartingScenarios.All.Select(scenario => scenario.Validate(content, variants) is { Count: > 0 } problems
            ? $"  {scenario.Id} | invalid: {string.Join("; ", problems)}"
            : $"  {scenario.Id} | valid"));
        return string.Join("\n", lines);
    }
}
