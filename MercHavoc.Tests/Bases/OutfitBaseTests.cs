using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Bases;

public class OutfitBaseTests
{
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000, [], []);

    private static Dictionary<string, string> Fitted(string catapults, string engineering, string? artillery = null)
    {
        var fitted = new Dictionary<string, string> { ["catapults"] = catapults, ["engineering"] = engineering };
        if (artillery != null)
            fitted["artillery"] = artillery;
        return fitted;
    }

    private static JObject Written(Company company) => JObject.Parse(JsonConvert.SerializeObject(CompanyDocument.From(company)));

    [Test]
    public void ANewBase_HasEachSectionsStart()
    {
        var outfitBase = new OutfitBase(BaseFixtures.Catalog);

        outfitBase.Fitted.Should().BeEquivalentTo(Fitted("two", "one"));
        outfitBase.EntryIn("catapults")!.Id.Should().Be("two");
        outfitBase.EntryIn("artillery").Should().BeNull();
        outfitBase.EntryIn("sensors").Should().BeNull();
        outfitBase.SquadLimit.Should().Be(2);
        outfitBase.Berths.Should().Be(1);
    }

    [Test]
    public void OfSeveralSections_TheHighestSquadAndBerthsCount()
    {
        var outfitBase = new OutfitBase(BaseFixtures.Catalog, Fitted("three", "two", "crane"));

        outfitBase.SquadLimit.Should().Be(3);
        outfitBase.Berths.Should().Be(3);
        outfitBase.Effects<BerthsEffect>().Should().BeEquivalentTo(new[] { new BerthsEffect(2), new BerthsEffect(3) });
    }

    [Test]
    public void WithoutContent_ItIsAUnitAndABerth()
    {
        var outfitBase = new OutfitBase(BaseCatalog.Empty, Fitted("three", "two"));

        outfitBase.SquadLimit.Should().Be(1);
        outfitBase.Berths.Should().Be(1);
        outfitBase.Fitted.Should().BeEquivalentTo(Fitted("three", "two"));
    }

    [Test]
    public void ACompany_KeepsItsBaseThroughARoundTrip()
    {
        var company = Company.Found(Scenario, baseCatalog: BaseFixtures.Catalog);
        var json = Written(company);
        json["Base"]!["Fitted"]!["catapults"] = "three";

        var read = CompanyDocument.Read(json.ToString(), baseCatalog: BaseFixtures.Catalog).Company!;

        company.SquadLimit.Should().Be(2);
        read.SquadLimit.Should().Be(3);
        JToken.DeepEquals(Written(read), json).Should().BeTrue();
    }

    [Test]
    public void UnknownIds_AreKeptAndDoNothing()
    {
        var json = Written(Company.Found(Scenario, baseCatalog: BaseFixtures.Catalog));
        json["Base"]!["Fitted"] = JObject.FromObject(new Dictionary<string, string>
        {
            ["artillery"] = "trebuchet", ["catapults"] = "nine", ["engineering"] = "two", ["kitchen"] = "big"
        });

        var read = CompanyDocument.Read(json.ToString(), baseCatalog: BaseFixtures.Catalog).Company!;

        read.Base.EntryIn("catapults")!.Id.Should().Be("two");
        read.Base.EntryIn("artillery").Should().BeNull();
        read.SquadLimit.Should().Be(2);
        read.Base.Berths.Should().Be(2);
        JToken.DeepEquals(Written(read), json).Should().BeTrue();
    }

    [Test]
    public void ACompanyWithoutABase_IsReadAsTheStart()
    {
        var json = Written(Company.Found(Scenario, baseCatalog: BaseFixtures.Catalog));
        json.Remove("Base");

        var read = CompanyDocument.Read(json.ToString(), baseCatalog: BaseFixtures.Catalog).Company!;

        read.Base.Fitted.Should().BeEquivalentTo(Fitted("two", "one"));
    }

    [Test]
    public void ASavedBase_IsWrittenBackUnchangedWithoutContent()
    {
        var json = Written(Company.Found(Scenario, baseCatalog: BaseFixtures.Catalog));

        var read = CompanyDocument.Read(json.ToString()).Company!;

        read.SquadLimit.Should().Be(1);
        JToken.DeepEquals(Written(read), json).Should().BeTrue();
    }
}
