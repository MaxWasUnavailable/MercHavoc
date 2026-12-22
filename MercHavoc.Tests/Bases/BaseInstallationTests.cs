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

public class BaseInstallationTests
{
    // 1000 base + 500 for the unit = 1500 a month, first due on day 31.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    // The unit carries a gun, so a refit to an empty loadout is a job.
    private static Company Outfit(int funds = 10000) => Company.Found(new StartingScenario("test", "Test", "", funds,
        [new UnitSpec("Creaker", "mech-guid", 1, [new WeaponFit(0, "gun-guid")], [])], []), BaseFixtures.Catalog);

    private static JObject Written(Company company) => JObject.Parse(JsonConvert.SerializeObject(CompanyDocument.From(company)));

    [Test]
    public void Install_ChargesThePrice_AndFitsTheEntryOnItsDay()
    {
        var company = Outfit();

        var outcome = company.Install("catapults", "three");

        outcome.Should().BeEquivalentTo(new { Succeeded = true, Cost = 300 });
        outcome.Installation.Should().Be(new BaseInstallation("catapults", "three", new CalendarDate(1), new CalendarDate(7)));
        company.Base.InstallationIn("catapults").Should().Be(outcome.Installation);
        company.Ledger.Entries[^1].Should().Be(new LedgerEntry(new CalendarDate(1), LedgerEntryKind.Base, -300, "Upgrade: Three catapults"));

        company.Advance(5, Upkeep).Installed.Should().BeEmpty();
        company.SquadLimit.Should().Be(2);

        company.Advance(1, Upkeep).Installed.Should().ContainSingle().Which.Entry.Id.Should().Be("three");
        company.SquadLimit.Should().Be(3);
        company.Base.InstallationIn("catapults").Should().BeNull();
    }

    [Test]
    public void Install_OfAnEntryThatTakesNoDays_FitsItAtOnce()
    {
        var company = Outfit();
        company.Fit("catapults", "three");

        var outcome = company.Install("catapults", "four");

        outcome.Should().BeEquivalentTo(new { Succeeded = true, Cost = 400, Installation = (BaseInstallation?)null });
        company.SquadLimit.Should().Be(4);
    }

    [Test]
    public void Installations_TakeNoBerth_AndRunSideBySide()
    {
        var company = Outfit();

        company.Install("catapults", "three").Succeeded.Should().BeTrue();
        company.Install("engineering", "two").Succeeded.Should().BeTrue();

        company.Refit(1, UnitLoadout.Empty, new RefitRates(2, 0)).Succeeded.Should().BeTrue();
        company.Timeline.Jobs.Should().ContainSingle();
        company.Upcoming(Upkeep).Select(e => (e.GetType(), e.Date.Day)).Should().Equal(
            (typeof(JobCompletion), 3), (typeof(InstallationDone), 5), (typeof(InstallationDone), 7), (typeof(UpkeepDue), 31));
    }

    [TestCase("catapults", "two", 10000, InstallRefusal.AlreadyFitted)]
    [TestCase("catapults", "four", 10000, InstallRefusal.NotTheNextLevel)]
    [TestCase("engineering", "two", 10000, InstallRefusal.SectionInWork)]
    [TestCase("catapults", "three", 499, InstallRefusal.InsufficientFunds)]
    public void Install_WhenRefused_ChangesNothing(string section, string entry, int funds, InstallRefusal refusal)
    {
        var company = Outfit(funds);
        company.Install("engineering", "two").Succeeded.Should().BeTrue();
        var before = Written(company);
        var asked = company.Base.Sections.Single(s => s.Id == section);

        company.InstallRefusalOf(asked, asked.Entry(entry)!).Should().Be(refusal);
        var outcome = company.Install(section, entry);

        outcome.Refusal.Should().Be(refusal);
        outcome.Installation.Should().BeNull();
        JToken.DeepEquals(Written(company), before).Should().BeTrue();
    }

    [Test]
    public void Install_WithExactlyThePrice_IsCarriedOut() => Outfit(300).Install("catapults", "three").Succeeded.Should().BeTrue();

    [Test]
    public void Install_OfALevelBelow_IsRefused()
    {
        var company = Outfit();
        company.Fit("catapults", "four");

        company.Install("catapults", "three").Refusal.Should().Be(InstallRefusal.NotTheNextLevel);
    }

    [TestCase("sensors", "one")]
    [TestCase("catapults", "nine")]
    public void Install_OfWhatTheContentDoesntHave_Throws(string section, string entry) =>
        Outfit().Invoking(company => company.Install(section, entry)).Should().Throw<ArgumentException>();

    [Test]
    public void Install_OfAnEndedOutfit_Throws()
    {
        var company = Outfit();
        company.Retire();

        company.Invoking(c => c.Install("catapults", "three")).Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void AModuleBoughtBefore_IsFittedAgainForNoScripInItsDays()
    {
        var company = Outfit();
        company.Install("artillery", "crane").Cost.Should().Be(100);
        company.Advance(2, Upkeep);
        company.Install("artillery", "winch").Cost.Should().Be(150);
        company.Base.EntryIn("artillery")!.Id.Should().Be("crane");
        company.Advance(3, Upkeep);
        var entries = company.Ledger.Entries.Count;

        var again = company.Install("artillery", "crane");

        again.Should().BeEquivalentTo(new { Succeeded = true, Cost = 0 });
        again.Installation!.Completes.Should().Be(company.Date.AddDays(2));
        company.Ledger.Entries.Should().HaveCount(entries);
        company.Base.EntryIn("artillery")!.Id.Should().Be("winch");
    }

    // The refit, the catapult and the month's upkeep all fall on day 31.
    [Test]
    public void OnOneDay_JobsComeFirst_ThenInstallations_ThenTheUpkeep()
    {
        var company = Outfit();
        company.Advance(24, Upkeep);
        company.Install("catapults", "three");
        company.Refit(1, UnitLoadout.Empty, new RefitRates(6, 0));
        Type[] order = [typeof(JobCompletion), typeof(InstallationDone)];

        company.Upcoming(Upkeep).Select(e => e.GetType()).Should().Equal([..order, typeof(UpkeepDue)]);
        var advance = company.WaitUntilNextEvent(Upkeep);

        advance.To.Should().Be(new CalendarDate(31));
        advance.Resolved().Select(e => e.GetType()).Should().Equal([..order, typeof(UpkeepCharge)]);
        advance.Charges.Should().ContainSingle().Which.Description.Should().Be("Upkeep for month 1: base 1,000 + upgrades 30 + 1 unit 500");
    }

    [Test]
    public void WaitUntilNextEvent_StopsAtAnInstallation()
    {
        var company = Outfit();
        company.Install("catapults", "three");

        company.WaitUntilNextEvent(Upkeep).To.Should().Be(new CalendarDate(7));
    }

    // The third catapult takes 6 days and the upkeep falls due on day 31.
    [TestCase(20, 1530)]
    [TestCase(25, 1530)]
    [TestCase(26, 1500)]
    public void NextUpkeep_CountsAnInstallationDoneByItsDay_AsAdvanceCharges(int installedOn, int amount)
    {
        var company = Outfit();
        company.Advance(installedOn - 1, Upkeep);
        company.Install("catapults", "three");

        company.NextUpkeep(Upkeep).Amount.Should().Be(amount);

        company.Advance(31 - installedOn, Upkeep).Charges.Should().ContainSingle().Which.Amount.Should().Be(-amount);
    }

    // The catapult's 300 leave Scrip for the upkeep of day 31 at the old rate and for all but one of that of day 61 at the new one.
    [Test]
    public void BankruptingUpkeep_CountsEachMonthsInstallations_AsAdvanceCharges()
    {
        var company = Outfit(300 + 1500 + 1529);
        company.Advance(26, Upkeep);
        company.Install("catapults", "three");

        var bankrupting = company.BankruptingUpkeep(40, Upkeep);

        bankrupting.Should().Be(new UpkeepForecast(new CalendarDate(61), 1530, "base 1,000 + upgrades 30 + 1 unit 500", -1));
        company.Advance(40, Upkeep).Should().BeEquivalentTo(new { To = new CalendarDate(61), WentBankrupt = true });
    }

    [Test]
    public void Fit_FitsAnyEntryAtOnce_AndEndsTheSectionsWork()
    {
        var company = Outfit();
        company.Install("catapults", "three");

        company.Fit("catapults", "four");

        company.SquadLimit.Should().Be(4);
        company.Base.InstallationIn("catapults").Should().BeNull();
        company.Advance(10, Upkeep).Installed.Should().BeEmpty();
        company.SquadLimit.Should().Be(4);
    }

    [Test]
    public void ACompany_KeepsItsInstallationsAndModulesThroughARoundTrip()
    {
        var company = Outfit();
        company.Install("artillery", "crane");
        company.Advance(2, Upkeep);
        company.Install("artillery", "winch");
        company.Install("catapults", "three");

        var read = CompanyDocument.Read(Written(company).ToString(), BaseFixtures.Catalog).Company!;

        JToken.DeepEquals(Written(read), Written(company)).Should().BeTrue();
        read.Base.InstallationIn("catapults")!.Completes.Should().Be(new CalendarDate(9));
        read.Advance(6, Upkeep).Installed.Select(done => done.Entry.Id).Should().Equal("winch", "three");
        read.Install("artillery", "crane").Cost.Should().Be(0);
    }

    [Test]
    public void AnInstallationTheContentDoesntHave_IsKeptAndDoesNothing()
    {
        var company = Outfit();
        company.Install("catapults", "three");
        var json = Written(company);
        json["Base"]!["InWork"]![0]!["Entry"] = "nine";

        var read = CompanyDocument.Read(json.ToString(), BaseFixtures.Catalog).Company!;

        read.Base.InstallationIn("catapults").Should().BeNull();
        read.Upcoming(Upkeep).Should().ContainSingle().Which.Should().BeOfType<UpkeepDue>();
        read.Advance(10, Upkeep).Installed.Should().BeEmpty();
        read.SquadLimit.Should().Be(2);
        JToken.DeepEquals(Written(read)["Base"], json["Base"]).Should().BeTrue();
        read.Install("catapults", "three").Succeeded.Should().BeTrue();
    }

    [Test]
    public void AnInstallationWhoseDayPassedWithoutItsContent_IsFittedOnceTheContentIsBack()
    {
        var company = Outfit();
        company.Install("catapults", "three");
        var without = CompanyDocument.Read(Written(company).ToString(), BaseCatalog.Empty).Company!;
        without.Advance(10, Upkeep);

        var read = CompanyDocument.Read(Written(without).ToString(), BaseFixtures.Catalog).Company!;

        read.SquadLimit.Should().Be(3);
        read.Base.InstallationIn("catapults").Should().BeNull();
    }
}
