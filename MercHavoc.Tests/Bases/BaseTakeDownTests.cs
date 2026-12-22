using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Bases;

public class BaseTakeDownTests
{
    // 1000 base + 500 for each unit = 2000 a month, first due on day 31.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    // Each unit carries a gun, so a refit to an empty loadout is a job.
    private static Company Outfit(params (string Section, string Entry)[] fitted)
    {
        var unit = new UnitSpec("Creaker", "mech-guid", 1, [new WeaponFit(0, "gun-guid")], []);
        var company = Company.Found(new StartingScenario("test", "Test", "", 10000, [unit, unit], []), BaseFixtures.Catalog);
        foreach (var (section, entry) in fitted)
            company.Fit(section, entry);
        return company;
    }

    private static JObject Written(Company company) => JObject.Parse(JsonConvert.SerializeObject(CompanyDocument.From(company)));

    private static Company Reread(Company company) => CompanyDocument.Read(Written(company).ToString(), BaseFixtures.Catalog).Company!;

    private static BaseSection Section(Company company, string id) => company.Base.Sections.Single(section => section.Id == id);

    [Test]
    public void ALevel_GoesDownOneAtOnce_WithoutARefund()
    {
        var company = Outfit(("catapults", "four"));
        company.TakeDown("catapults");
        company.SquadLimit.Should().Be(3);
        company.NextUpkeep(Upkeep).Amount.Should().Be(2030);

        var takeDown = company.TakeDown("catapults");

        takeDown.Should().BeEquivalentTo(new { Succeeded = true, UpkeepChange = -30, SquadLimit = 2, Taken = new { Id = "three" }, Left = new { Id = "two" } });
        company.SquadLimit.Should().Be(2);
        company.NextUpkeep(Upkeep).Amount.Should().Be(2000);
        company.Funds.Should().Be(10000);
        Reread(company).SquadLimit.Should().Be(2);
        company.Install("catapults", "three").Cost.Should().Be(300, "a level is paid for again");
    }

    [Test]
    public void AModule_ComesOut_AndIsPaidForAgain()
    {
        var company = Outfit(("artillery", "crane"));

        company.TakeDown("artillery").Should().BeEquivalentTo(new { Succeeded = true, UpkeepChange = -10, Left = (BaseEntry?)null });

        company = Reread(company);
        company.Base.EntryIn("artillery").Should().BeNull();
        company.Base.UpkeepOn(company.Date).Should().Be(0);
        company.Install("artillery", "crane").Cost.Should().Be(100);
    }

    [Test]
    public void AModuleOtherThanTheStart_GivesWayToTheStart()
    {
        BaseEntry small = new("small", "Small", 0, 0, 0, [], "small"), large = new("large", "Large", 10, 0, 5, [], "large");
        var catalog = new BaseCatalog([new BaseSection("artillery", "Artillery", BaseSectionKind.Modules, small, [large, small])]);
        var company = Company.Found(new StartingScenario("test", "Test", "", 10, [], []), catalog);
        company.Install("artillery", "large");

        company.TakeDown("artillery").Left.Should().Be(small);

        company.Base.EntryIn("artillery").Should().Be(small);
        company.TakeDown("artillery").Refusal.Should().Be(TakeDownRefusal.AtStart);
    }

    [TestCase("catapults", TakeDownRefusal.AtStart)]
    [TestCase("artillery", TakeDownRefusal.AtStart, TestName = "Refused_AnEmptySection")]
    [TestCase("engineering", TakeDownRefusal.AtStart, TestName = "Refused_AtItsStartWhileInWork")]
    public void WhenRefused_NothingChanges(string section, TakeDownRefusal refusal)
    {
        var company = Outfit();
        company.Install("engineering", "two");
        Refused(company, section, refusal);
    }

    [Test]
    public void ASectionInWork_IsRefused()
    {
        var company = Outfit(("artillery", "crane"));
        company.Install("artillery", "winch").Succeeded.Should().BeTrue();

        Refused(company, "artillery", TakeDownRefusal.SectionInWork);
    }

    [Test]
    public void ALevelBelowTheStart_IsRefused()
    {
        var levels = Section(Outfit(), "catapults").Entries;
        var section = new BaseSection("catapults", "Catapults", BaseSectionKind.Levels, levels[1], levels);
        var outfitBase = new OutfitBase(new BaseCatalog([section]), [new KeyValuePair<string, string>("catapults", "two")]);

        outfitBase.TakeDownOf(section).Refusal.Should().Be(TakeDownRefusal.AtStart);
    }

    [Test]
    public void JobsInWork_RunOnBeyondTheBerthsLeft()
    {
        var company = Outfit(("engineering", "two"));
        var rates = new RefitRates(2, 0);
        company.Refit(1, UnitLoadout.Empty, rates);
        company.Refit(2, UnitLoadout.Empty, rates);

        company.TakeDown("engineering").Succeeded.Should().BeTrue();

        company.Base.Berths.Should().Be(1);
        company.Advance(2, Upkeep).Completed.Should().HaveCount(2);
    }

    [Test]
    public void AnEndedOutfit_AndAnUnknownSection_Throw()
    {
        var company = Outfit(("catapults", "three"));
        company.Invoking(c => c.TakeDown("sensors")).Should().Throw<ArgumentException>();
        company.Retire();

        company.Invoking(c => c.TakeDown("catapults")).Should().Throw<InvalidOperationException>();
    }

    private static void Refused(Company company, string section, TakeDownRefusal refusal)
    {
        var before = Written(company);

        company.Base.TakeDownOf(Section(company, section)).Refusal.Should().Be(refusal);
        company.TakeDown(section).Refusal.Should().Be(refusal);

        JToken.DeepEquals(Written(company), before).Should().BeTrue();
    }
}
