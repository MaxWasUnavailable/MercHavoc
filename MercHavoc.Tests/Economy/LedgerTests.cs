using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Economy;

public class LedgerTests
{
    [Test]
    public void Record_KeepsTheBalanceAndListsRecentEntriesNewestFirst()
    {
        var ledger = new Ledger([]);
        ledger.Record(new CalendarDate(1), LedgerEntryKind.Founding, 5000, "Starting funds");
        ledger.Record(new CalendarDate(31), LedgerEntryKind.Upkeep, -2000, "Upkeep");
        var latest = ledger.Record(new CalendarDate(61), LedgerEntryKind.Upkeep, -4000, "Upkeep");

        ledger.Balance.Should().Be(-1000);
        ledger.Recent(2).Should().Equal(latest, ledger.Entries[1]);
    }
}
