using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Economy;

namespace MercHavoc.Tests.Outfits;

public class WaitChoiceTests
{
    // 1000 base + 500 for each of the two units = 2000 a month, first due on day 31.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    // Refits complete on day 6 and day 36, the upkeep falls due on day 31.
    private static Company Outfit(int funds)
    {
        UnitSpec Armed(string name) => new(name, StockFixtures.Mech, 1, [new WeaponFit(0, StockFixtures.Gun)], []);
        var company = Company.Found(new StartingScenario("test", "Test", "", funds, [Armed("Creaker"), Armed("Pothole")], []),
            BaseFixtures.Of(berths: 2), settings: StockFixtures.Settings(7));
        company.Refit(1, UnitLoadout.Empty, new RefitRates(5, 0));
        company.Refit(2, UnitLoadout.Empty, new RefitRates(35, 0));
        return company;
    }

    private static WaitChoice Selecting(Company company, int index)
    {
        var choice = new WaitChoice();
        choice.Select(company.Upcoming(Upkeep)[index]);
        return choice;
    }

    [TestCase(WaitKind.OneDay, 2)]
    [TestCase(WaitKind.NextEvent, 6)]
    [TestCase(WaitKind.SelectedEvent, 36)]
    public void Request_WithinTheFunds_GivesTheDaysToTheRightDay(WaitKind kind, int day)
    {
        var company = Outfit(2000);
        var choice = Selecting(company, 2);

        var days = choice.Request(company, kind, Upkeep);

        company.Advance(days!.Value, Upkeep).Should().BeEquivalentTo(new { To = new CalendarDate(day), WentBankrupt = false });
        choice.Asked.Should().BeNull();
    }

    [TestCase(WaitKind.OneDay)]
    [TestCase(WaitKind.NextEvent)]
    [TestCase(WaitKind.SelectedEvent)]
    public void Request_ReachingAnUpkeepTheFundsDontCover_AsksUntilConfirmed(WaitKind kind)
    {
        var company = Outfit(1999);
        company.Advance(29, Upkeep);
        var choice = Selecting(company, 1);

        choice.Request(company, kind, Upkeep).Should().BeNull();
        choice.Asked.Should().Be(kind);

        var days = choice.Confirm(company, Upkeep);

        company.Advance(days, Upkeep).Should().BeEquivalentTo(new { To = new CalendarDate(31), WentBankrupt = true });
        choice.Asked.Should().BeNull();
    }

    [Test]
    public void Select_TakesAnotherEvent_AndTheSameAgainDropsIt()
    {
        var company = Outfit(2000);
        var events = company.Upcoming(Upkeep);
        var choice = Selecting(company, 0);

        choice.Select(events[1]);
        choice.Selected.Should().Be(events[1]);

        choice.Select(events[1]);
        choice.Selected.Should().BeNull();
    }

    [TestCase(0, false)]
    [TestCase(1, true)]
    public void IsPastNextEvent_OnlyForAnEventOnALaterDay(int index, bool past) =>
        Selecting(Outfit(2000), index).IsPastNextEvent(Outfit(2000), Upkeep).Should().Be(past);

    [Test]
    public void SelectAndCancel_DropTheQuestion()
    {
        var company = Outfit(0);
        var choice = Selecting(company, 1);

        choice.Request(company, WaitKind.SelectedEvent, Upkeep);
        choice.Cancel();
        choice.Asked.Should().BeNull();

        choice.Request(company, WaitKind.SelectedEvent, Upkeep);
        choice.Select(company.Upcoming(Upkeep)[2]);
        choice.Asked.Should().BeNull();
    }

    [Test]
    public void Refresh_DropsASelectionThatIsOver_AndAQuestionThatNoLongerStands()
    {
        var company = Outfit(0);
        var choice = Selecting(company, 0);
        choice.Request(company, WaitKind.OneDay, Upkeep).Should().Be(1);
        choice.Refresh(company, Upkeep);
        choice.Selected.Should().NotBeNull();

        company.Advance(5, Upkeep);
        choice.Request(company, WaitKind.NextEvent, Upkeep).Should().BeNull();
        company.Ledger.Record(company.Date, LedgerEntryKind.Contract, 2000, "Pay");
        choice.Refresh(company, Upkeep);

        choice.Selected.Should().BeNull();
        choice.Asked.Should().BeNull();
    }

    [Test]
    public void Refresh_DropsAQuestionTheFundsNowCover_AndKeepsTheSelection()
    {
        var company = Outfit(0);
        company.Advance(29, Upkeep);
        var choice = Selecting(company, 1);
        choice.Request(company, WaitKind.OneDay, Upkeep).Should().BeNull();
        choice.Refresh(company, Upkeep);
        choice.Asked.Should().Be(WaitKind.OneDay);

        company.Ledger.Record(company.Date, LedgerEntryKind.Contract, 2000, "Pay");
        choice.Refresh(company, Upkeep);

        choice.Asked.Should().BeNull();
        choice.Selected.Should().NotBeNull();
    }

    [Test]
    public void Resolved_ListsWhatAWaitWentThrough_InTheOrderItHappened()
    {
        var company = Outfit(2000);
        StockFixtures.Market().Restock(company, 2);

        var resolved = company.Advance(35, Upkeep).Resolved();

        resolved.Select(e => (e.GetType(), e.Date.Day)).Should().Equal(
            (typeof(JobCompletion), 6), (typeof(MarketRestock), 8), (typeof(UpkeepCharge), 31), (typeof(JobCompletion), 36));
    }
}
