using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>A repair quote's rows in a <see cref="StatTable" />, each with its price and days.</summary>
internal static class RepairRows
{
    /// <summary>A row per part to repair.</summary>
    public static IEnumerable<TableRow> Of(RepairQuote quote) =>
        quote.Lines.Select(line => new TableRow(Formats.Capitalised(SectionNames.Display(line.Part)), Work(line.Cost, line.Days)));

    /// <summary>What the parts come to.</summary>
    public static TableRow Total(RepairQuote quote) => new("Total", Work(quote.Cost, quote.Days));

    private static string Work(int cost, int days) => $"{MercText.Scrip(cost)}, {MercText.Days(days)}";
}
