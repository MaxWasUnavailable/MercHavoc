using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Outfits;

public class OutfitStatusTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";

    // 1000 base + 2000 for the mech = 3000 a month, first due on day 31.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int> { [Mech] = 2000 });

    private static Company Outfit(int funds) => Company.Found(new StartingScenario("test", "Test", "", funds,
        [new UnitSpec("Creaker", Mech, 1, [new WeaponFit(0, Gun)], [])], []), BaseFixtures.Catalog);

    [Test]
    public void Of_FundsCoveringTwoUpkeeps_ShowsTheDateFundsAndUpkeepCountdown()
    {
        var status = OutfitStatus.Of(Outfit(7000), Upkeep);

        status.Date.Should().Be(new StatusField("Day 1", "Month 1"));
        status.Funds.Should().Be(new StatusField("7,000", "Scrip", StatusTone.Good));
        status.Upkeep.Should().Be(new StatusField("3,000", "Upkeep in 30 days"));
        status.NextJob.Should().BeNull();
    }

    [TestCase(6000, StatusTone.Good)]
    [TestCase(5000, StatusTone.Warning)]
    [TestCase(3000, StatusTone.Warning)]
    public void Of_FundsCoveringTwoUpkeeps_AreGood_CoveringOnlyTheNext_Warn(int funds, StatusTone tone) =>
        OutfitStatus.Of(Outfit(funds), Upkeep).Funds.ValueTone.Should().Be(tone);

    [Test]
    public void Of_FundsShortOfTheNextUpkeep_AlertsOnFundsAndUpkeep()
    {
        var status = OutfitStatus.Of(Outfit(2000), Upkeep);

        status.Funds.ValueTone.Should().Be(StatusTone.Alert);
        status.Upkeep.Should().Be(new StatusField("3,000", "Upkeep in 30 days", StatusTone.Alert, StatusTone.Alert));
    }

    [TestCase(29, "Upkeep tomorrow", StatusTone.Warning)]
    [TestCase(27, "Upkeep in 3 days", StatusTone.Warning)]
    [TestCase(26, "Upkeep in 4 days", StatusTone.Normal)]
    public void Of_UpkeepWithinThreeDays_WarnsOnItsCountdown(int daysPassed, string caption, StatusTone tone)
    {
        var company = Outfit(7000);
        company.Advance(daysPassed, Upkeep);

        OutfitStatus.Of(company, Upkeep).Upkeep.Should().Be(new StatusField("3,000", caption, CaptionTone: tone));
    }

    [Test]
    public void Of_JobCompletingBeforeTheUpkeep_ShowsItAsTheNextJob()
    {
        var company = Outfit(7000);
        company.Refit(1, UnitLoadout.Empty, new RefitRates(2, 0));

        OutfitStatus.Of(company, Upkeep).NextJob.Should().Be(new StatusField("#1 Creaker", "Refit done in 2 days", CaptionTone: StatusTone.Warning));
    }

    [Test]
    public void Of_JobCompletingAfterTheUpkeep_ShowsNoNextJob()
    {
        var company = Outfit(7000);
        company.Refit(1, UnitLoadout.Empty, new RefitRates(40, 0));

        OutfitStatus.Of(company, Upkeep).NextJob.Should().BeNull();
    }

    [Test]
    public void Of_InstallationDoneBeforeTheUpkeep_ShowsItAsTheNextJob()
    {
        var company = Outfit(7000);
        company.Install("catapults", "three");

        OutfitStatus.Of(company, Upkeep).NextJob.Should().Be(new StatusField("Three catapults", "Installed in 6 days"));
    }

    [Test]
    public void Of_SectionRepairDoneBeforeTheUpkeep_ShowsItAsTheNextJob()
    {
        var company = Company.Found(new StartingScenario("test", "Test", "", 7000, [], [], ["catapults"]), BaseFixtures.Catalog);
        company.RepairSection("catapults");

        OutfitStatus.Of(company, Upkeep).NextJob.Should().Be(new StatusField("Catapults", "Repaired in 3 days", CaptionTone: StatusTone.Warning));
    }

    [Test]
    public void Of_EndedOutfit_ShowsHowItEndedWithoutUpkeep()
    {
        var company = Outfit(2000);
        company.Advance(30, Upkeep);

        var status = OutfitStatus.Of(company, Upkeep);

        status.Date.Should().Be(new StatusField("Bankrupt", "Day 31 (month 2)", StatusTone.Alert));
        status.Funds.Should().Be(new StatusField("-1,000", "Scrip", StatusTone.Alert));
        status.Upkeep.Should().BeNull();
        status.NextJob.Should().BeNull();
    }

    [Test]
    public void Of_OutfitRetiredWithNoFunds_ShowsThemWithoutTone()
    {
        var company = Outfit(0);
        company.Retire();

        var status = OutfitStatus.Of(company, Upkeep);

        status.Date.Should().Be(new StatusField("Retired", "Day 1 (month 1)"));
        status.Funds.Should().Be(new StatusField("0", "Scrip"));
    }

    [Test]
    public void Of_WithoutUpkeepRates_ShowsFundsWithoutTone()
    {
        var status = OutfitStatus.Of(Outfit(7000), null);

        status.Funds.Should().Be(new StatusField("7,000", "Scrip"));
        status.Upkeep.Should().BeNull();
    }
}
