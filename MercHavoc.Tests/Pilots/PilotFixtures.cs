using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Tests.Economy;
using Newtonsoft.Json;
using NUnit.Framework;

namespace MercHavoc.Tests.Pilots;

/// <summary>The shipped pilot files, and outfits that use them.</summary>
internal static class PilotFixtures
{
    public static readonly PilotSkills Founding = new(3, 1, 1);

    public static IReadOnlyDictionary<string, string> Files { get; } =
        Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "pilots"))
            .ToDictionary(path => Path.GetFileName(path), File.ReadAllText);

    public static PilotBook Book { get; } = PilotBook.Parse(Files).Book!;

    /// <summary>An outfit whose market has had its first restock.</summary>
    public static Company Outfit(int funds = 50000, long seed = 7, BaseCatalog? baseCatalog = null, params PilotSkills[] pilots)
    {
        var company = Company.Found(new StartingScenario("test", "Test", "", funds, [new UnitSpec("Creaker", StockFixtures.Mech, 1, [], [])], [], Pilots: pilots),
            baseCatalog ?? BaseFixtures.Catalog, seed, StockFixtures.Settings(7), Book);
        StockFixtures.Market().Restock(company, 2);
        return company;
    }

    public static Company Reloaded(Company company) =>
        CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;
}
