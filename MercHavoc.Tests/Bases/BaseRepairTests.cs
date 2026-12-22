using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Economy;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Bases;

public class BaseRepairTests
{
    // 1000 base + 500 for the unit = 1500 a month, first due on day 31.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    // The unit carries a gun, so a refit to an empty loadout is a job.
    private static StartingScenario Scenario(int funds, params ScenarioPick<string>[] damaged) => new("test", "Test", "", funds,
        [new UnitSpec("Creaker", "mech-guid", 1, [new WeaponFit(0, "gun-guid")], [])], [], damaged);

    private static Company Outfit(int funds = 10000) => Company.Found(Scenario(funds, "catapults", "artillery"), BaseFixtures.Catalog);

    private static JObject Written(Company company) => JObject.Parse(JsonConvert.SerializeObject(CompanyDocument.From(company)));

    private static Company Reread(Company company, BaseCatalog? catalog = null) =>
        CompanyDocument.Read(Written(company).ToString(), catalog ?? BaseFixtures.Catalog).Company!;

    private static BaseSection Section(Company company, string id) => company.Base.Sections.Single(section => section.Id == id);

    [Test]
    public void ADamagedSection_StillGivesWhatItStartsWith()
    {
        var company = Outfit();

        company.Base.Sections.Where(section => company.Base.IsDamaged(section.Id)).Select(section => section.Id).Should().Equal("catapults", "artillery");
        company.SquadLimit.Should().Be(2);
        company.NextUpkeep(Upkeep).Amount.Should().Be(1500);
    }

    [Test]
    public void ARepair_ChargesItsPrice_AndTheSectionCanBeUpgradedFromItsDayOn()
    {
        var company = Outfit();

        var outcome = company.RepairSection("catapults");

        outcome.Should().BeEquivalentTo(new { Succeeded = true, Cost = 60 });
        outcome.Work.Should().Be(new BaseInstallation("catapults", null, new CalendarDate(1), new CalendarDate(4)));
        company.Ledger.Entries[^1].Should().Be(new LedgerEntry(new CalendarDate(1), LedgerEntryKind.Base, -60, "Repair: Catapults"));
        company.NextUpkeep(Upkeep).Amount.Should().Be(1500);

        company.Advance(2, Upkeep).Installed.Should().BeEmpty();
        company.Base.IsDamaged("catapults").Should().BeTrue();
        company.Install("catapults", "three").Refusal.Should().Be(InstallRefusal.SectionInWork);

        company.Advance(1, Upkeep).Installed.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Section = new { Id = "catapults" }, Entry = (BaseEntry?)null });
        company.Base.IsDamaged("catapults").Should().BeFalse();
        company.Base.EntryIn("catapults")!.Id.Should().Be("two");
        company.Install("catapults", "three").Succeeded.Should().BeTrue();
    }

    [Test]
    public void ARepairThatTakesNoDays_IsDoneAtOnce()
    {
        var company = Outfit();

        company.RepairSection("artillery").Should().BeEquivalentTo(new { Succeeded = true, Cost = 0, Work = (BaseInstallation?)null });

        company.Base.IsDamaged("artillery").Should().BeFalse();
    }

    [Test]
    public void ARepair_TakesNoBerth_AndIsOnTheTimeline()
    {
        var company = Outfit();
        company.RepairSection("catapults");

        company.Refit(1, UnitLoadout.Empty, new RefitRates(2, 0)).Succeeded.Should().BeTrue();

        company.Upcoming(Upkeep).Select(e => (e.GetType(), e.Date.Day)).Should().Equal((typeof(JobCompletion), 3), (typeof(InstallationDone), 4), (typeof(UpkeepDue), 31));
    }

    // Restocks come on day 11, 21 and 31, the day the upkeep is due and the repair begun on day 28 is done.
    [Test]
    public void OnOneDay_ARepairComesFirst_ThenTheUpkeep_ThenTheRestock()
    {
        var company = Company.Found(Scenario(10000, "catapults"), BaseFixtures.Catalog, 7, StockFixtures.Settings(10));
        StockFixtures.Market().Restock(company, 2);
        company.Advance(27, Upkeep);
        StockFixtures.Market().Restock(company, 2);
        company.RepairSection("catapults");

        var advance = company.WaitUntilNextEvent(Upkeep);

        advance.Resolved().Select(e => (e.GetType(), e.Date.Day)).Should().Equal((typeof(InstallationDone), 31), (typeof(UpkeepCharge), 31), (typeof(MarketRestock), 31));
        company.Base.IsDamaged("catapults").Should().BeFalse();
        company.Funds.Should().Be(10000 - 60 - 1500);
        StockFixtures.Market().Restock(company, 2).Should().BeTrue();
        company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Day.Should().Be(41);
    }

    [TestCase("engineering", 10000, SectionRepairRefusal.NotDamaged)]
    [TestCase("catapults", 10000, SectionRepairRefusal.SectionInWork)]
    [TestCase("catapults", 59, SectionRepairRefusal.InsufficientFunds)]
    public void WhenRefused_NothingChanges(string section, int funds, SectionRepairRefusal refusal)
    {
        var company = Outfit(funds);
        if (refusal == SectionRepairRefusal.SectionInWork)
            company.RepairSection(section);
        var before = Written(company);

        company.RepairRefusalOf(Section(company, section)).Should().Be(refusal);
        company.RepairSection(section).Should().BeEquivalentTo(new { Refusal = refusal, Work = (BaseInstallation?)null });

        JToken.DeepEquals(Written(company), before).Should().BeTrue();
    }

    [Test]
    public void ADamagedSection_CantBeUpgradedFittedOrTakenDown()
    {
        var company = Outfit();
        var before = Written(company);

        company.Install("catapults", "three").Refusal.Should().Be(InstallRefusal.SectionDamaged);
        company.Install("artillery", "crane").Refusal.Should().Be(InstallRefusal.SectionDamaged);
        company.TakeDown("catapults").Refusal.Should().Be(TakeDownRefusal.SectionDamaged);
        company.Invoking(c => c.Fit("catapults", "three")).Should().Throw<InvalidOperationException>();

        JToken.DeepEquals(Written(company), before).Should().BeTrue();
        company.Install("engineering", "two").Succeeded.Should().BeTrue();
    }

    [Test]
    public void AnEndedOutfit_AndAnUnknownSection_Throw()
    {
        var company = Outfit();
        company.Invoking(c => c.RepairSection("sensors")).Should().Throw<ArgumentException>();
        company.Retire();

        company.Invoking(c => c.RepairSection("catapults")).Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void CompleteWork_EndsARepairOrAnInstallationAtOnce()
    {
        var company = Outfit();
        company.RepairSection("catapults");
        company.Install("engineering", "two");

        company.CompleteWork("catapults").Should().BeTrue();
        company.CompleteWork("engineering").Should().BeTrue();
        company.CompleteWork("artillery").Should().BeFalse();

        company.Base.IsDamaged("catapults").Should().BeFalse();
        company.Base.Berths.Should().Be(2);
        company.Base.Installations.Should().BeEmpty();
    }

    [Test]
    public void ACompany_KeepsItsDamageAndRepairsThroughARoundTrip()
    {
        var company = Outfit();
        company.RepairSection("catapults");

        var read = Reread(company);

        JToken.DeepEquals(Written(read), Written(company)).Should().BeTrue();
        read.Advance(3, Upkeep);
        read.Base.IsDamaged("catapults").Should().BeFalse();
        read.Base.IsDamaged("artillery").Should().BeTrue();
    }

    [Test]
    public void DamageTheContentDoesntHave_IsKeptAndDoesNothing()
    {
        var company = Outfit();
        company.RepairSection("catapults");

        var without = Reread(company, BaseCatalog.Empty);

        without.Base.IsDamaged("artillery").Should().BeFalse();
        without.Advance(10, Upkeep).Installed.Should().BeEmpty();
        var read = Reread(without);
        read.Base.IsDamaged("artillery").Should().BeTrue();
        read.Base.IsDamaged("catapults").Should().BeFalse("its repair's day has passed");
    }

    [Test]
    public void Found_DamagesTheSectionsThePicksDrew()
    {
        var scenario = Scenario(10000, new ScenarioPick<string>(2, [new("catapults"), new("engineering"), new("artillery")]));

        var company = Company.Found(scenario, BaseFixtures.Catalog, 7);

        company.Base.Damaged.Should().HaveCount(2).And.BeEquivalentTo(scenario.Roll(7).Damaged);
    }

    [Test]
    public void ShippedRepairs_CostWellBelowEachSectionsFirstUpgrade()
    {
        var sections = BaseFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "base.json"))).Catalog!.Sections;

        foreach (var section in sections)
        {
            var upgrades = section.Entries.Where(entry => entry != section.Start).ToList();
            section.RepairPrice.Should().BeInRange(1, upgrades.Min(entry => entry.Price) / 3);
            section.RepairDays.Should().BeInRange(1, upgrades.Min(entry => entry.InstallDays));
        }
    }
}
