using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Items;
using MercHavoc.Plugin.Items;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc item-variants</c> subcommand: the well-formed item variants of the content files, each in play or left
///     out, and the problems found in the files, against the game's own items and copying them.
/// </summary>
internal static class ItemVariantReport
{
    public const string Usage = "item-variants";

    public static string Run()
    {
        if (!GameItems.Load().All.Any())
            throw new CommandException("The game's items aren't loaded yet");

        var parsed = ItemVariantContent.Parsed;
        var lines = new List<string>
        {
            $"{ItemVariants.All.Count} of {parsed.All.Count} item variant(s) in play" +
            (ItemVariants.IsEnabled ? "" : $" (feature '{ItemVariants.FeatureName}' is disabled)")
        };
        lines.AddRange(parsed.All.Select(Describe));
        lines.AddRange(parsed.Errors.Concat(ItemVariants.Problems).Select(problem => $"  problem: {problem}"));
        return string.Join("\n", lines);
    }

    // "  item:ac20-long-barrel | AC-20 Long Barrel | base AC-20 (<guid>) | price x1.15 | market | effects [damage +10%] | damage rows [Kinetic 30.8; Explosive 4] | traits [long-barrel: Spread -20%] | jam 2% 1.5 s | heat 2 per shot, cools 25/s".
    private static string Describe(ItemVariant itemVariant)
    {
        var inPlay = ItemVariants.All.FirstOrDefault(other => other.Id == itemVariant.Id);
        var price = itemVariant.Price is { } fixedPrice ? $"price {fixedPrice}" : string.Format(CultureInfo.InvariantCulture, "price x{0:0.###}", itemVariant.PriceFactor);
        var places = itemVariant.Availability.Count == 0 ? "wrecks only" : string.Join(", ", itemVariant.Availability).ToLowerInvariant();
        var effects = $"effects [{string.Join(", ", itemVariant.Effects.OrderBy(effect => effect.Kind).Select(effect => effect.Summary))}]";
        var traits = inPlay != null ? UnitBayReport.Describe(inPlay.Traits) : $"traits [{string.Join("; ", itemVariant.TraitIds)}]";
        return $"  {itemVariant.Key} | {itemVariant.Name} | base {GameContent.Names()(itemVariant.Item)} ({itemVariant.Item}) | {price} | {places} | {effects}{DamageOf(itemVariant)} | {traits}{Describe(itemVariant.Autoloader)}{Describe(itemVariant.Faults)}{Keywords(itemVariant)}" +
               (inPlay == null ? " | left out" : "");
    }

    // " | damage rows [Kinetic 30.8; Explosive 4]", as the card shows them.
    private static string DamageOf(ItemVariant itemVariant)
    {
        var copy = ItemVariants.Copies.FirstOrDefault(item => item.UnlockGuid == itemVariant.Key);
        var rows = copy == null ? [] : DamageRows.Of(copy).Select(row => $"{row.PropertyTypeData.TypeName} {row.Value}").ToList();
        return rows.Count == 0 ? "" : $" | damage rows [{string.Join("; ", rows)}]";
    }

    // " | autoloader after 0 s, 3/s".
    private static string Describe(WeaponAutoloader? autoloader) => autoloader == null ? ""
        : string.Format(CultureInfo.InvariantCulture, " | autoloader after {0:0.##} s{1}", autoloader.Delay,
            autoloader.Rate is { } rate ? string.Format(CultureInfo.InvariantCulture, ", {0:0.##}/s", rate) : "");

    // " | keywords [Autoloader 0 s; Jams 2% (Clears 1.5 s); Unique]".
    private static string Keywords(ItemVariant itemVariant) =>
        itemVariant.Keywords.Count == 0 ? "" : $" | keywords [{string.Join("; ", itemVariant.Keywords.Select(Keyword))}]";

    private static string Keyword(CardKeyword keyword) => CardKeywordLines.Book.Resolve(keyword) is { } text
        ? (text.Value.Length == 0 ? text.Name : $"{text.Name} {text.Value}") + (text.Rows.Count == 0 ? "" : $" ({string.Join(", ", text.Rows.Select(row => $"{row.Name} {row.Value}"))})")
        : $"{keyword.Id} (no keyword text)";

    private static string Describe(WeaponFaults faults) =>
        (faults.Jam is { } jam ? string.Format(CultureInfo.InvariantCulture, " | jam {0:0.##}% {1:0.##} s", jam.ChancePercent, jam.ClearSeconds) : "") +
        (faults.Heat is { } heat ? string.Format(CultureInfo.InvariantCulture, " | heat {0:0.##} per shot, cools {1:0.##}/s", heat.PerShot, heat.CoolPerSecond) : "");
}
