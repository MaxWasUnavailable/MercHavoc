using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>The rows of a repair in a <see cref="StatTable" />: its quote's, each with its price and days, and the berths.</summary>
internal static class RepairRows
{
    /// <summary>A row per part to repair.</summary>
    public static IEnumerable<TableRow> Of(RepairQuote quote) =>
        quote.Lines.Select(line => new TableRow(Formats.Capitalised(SectionNames.Display(line.Part)), Work(line.Cost, line.Days)));

    /// <summary>What the parts come to, in the colour of a refusal while the <paramref name="funds" /> don't cover it.</summary>
    public static TableRow Total(RepairQuote quote, int funds) =>
        new("Total", Work(quote.Cost, quote.Days), color: quote.Cost > funds ? NativeWidgets.RefusalColor : null);

    /// <summary>"1 of 2 busy": the berths of the base with a unit in work, in the colour of a refusal while every one has.</summary>
    public static TableRow Berths(Company company) =>
        new("Berths", $"{Formats.Share(company.BusyBerths, company.Base.Berths)} busy", color: company.BerthsFull ? NativeWidgets.RefusalColor : null);

    private static string Work(int cost, int days) => $"{MercText.Scrip(cost)}, {MercText.Days(days)}";
}
