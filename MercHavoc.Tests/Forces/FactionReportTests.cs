using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Economy;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Forces;

/// <summary>
///     Writes the <see cref="FactionReport" /> of the shipped factions and force recipes, or of what-if copies, to the file
///     named by <see cref="OutputVariable" />. Variant prices are <see cref="FactionFixtures.ShippedPrices" />, or the market's
///     of a dump-items output when <see cref="DumpedMarket.Variable" /> is set.
/// </summary>
[Explicit("Writes a report to the file named by " + OutputVariable)]
public class FactionReportTests
{
    private const string OutputVariable = "MERCHAVOC_FACTION_REPORT";
    private const string FactionsVariable = "MERCHAVOC_FACTION_REPORT_FACTIONS";
    private const string RecipesVariable = "MERCHAVOC_FACTION_REPORT_RECIPES";
    private const string SeedsVariable = "MERCHAVOC_FACTION_REPORT_SEEDS";
    private const int DefaultSeeds = 500;

    [Test]
    public void Report()
    {
        var output = Variable(OutputVariable);
        if (output == null)
            Assert.Ignore($"Set {OutputVariable} to the file to write the faction report to.");

        var factionDirectory = Variable(FactionsVariable);
        var recipePath = Variable(RecipesVariable);
        var seeds = Variable(SeedsVariable) is { } count ? int.Parse(count, CultureInfo.InvariantCulture) : DefaultSeeds;
        var dump = DumpedMarket.PathFromEnvironment();
        var variantFiles = VariantFixtures.ShippedFiles();
        var book = VariantBook.Parse(variantFiles);
        var price = Prices(book, dump);

        var factionFile = FactionFile.Parse(factionDirectory == null ? FactionFixtures.ShippedFiles() : FactionFixtures.FilesIn(factionDirectory),
            book.All.Select(v => v.Id).ToList());
        var recipeFile = ForceRecipeFixtures.Shipped(ContractFixtures.Shipped().Content!, recipePath);
        Assert.That(factionFile.Factions, Is.Not.Null, string.Join(Environment.NewLine, factionFile.Errors));
        Assert.That(recipeFile.Content, Is.Not.Null, string.Join(Environment.NewLine, recipeFile.Errors));

        var problems = factionFile.Errors.Concat(recipeFile.Errors).ToList();
        var factions = new List<Faction>();
        foreach (var faction in factionFile.Factions!)
        {
            factions.Add(faction.Fielding(_ => true, price, [], out var notes));
            problems.AddRange(notes);
        }

        string[] header =
        [
            $"Factions: {Path.GetFileName(factionDirectory) ?? "shipped"}; recipes: {Path.GetFileName(recipePath) ?? "shipped"}",
            $"Variant prices: {(dump == null ? "FactionFixtures.ShippedPrices" : "the market of " + Path.GetFileName(dump))}"
        ];
        File.WriteAllText(output!, new FactionReport(recipeFile.Content!, variantFiles, seeds).Write(factions, header, problems));
        TestContext.Out.WriteLine($"Wrote the faction report to {output}");
    }

    // The variant prices: the market's of the dump-items output at dump, or the shipped prices without one.
    private static Func<string, int?> Prices(VariantBook book, string? dump)
    {
        if (dump == null)
            return FactionFixtures.PriceOf(FactionFixtures.ShippedPrices);
        var market = DumpedMarket.Open(dump, book);
        return id => market.FindVariant(id)?.Price;
    }

    private static string? Variable(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
