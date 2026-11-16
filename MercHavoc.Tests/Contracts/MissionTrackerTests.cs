using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class MissionTrackerTests
{
    [Test]
    public void Report_KeepsTheFirstEnding()
    {
        var tracker = new MissionTracker();

        tracker.Record(ContractEnding.TimeLimitExpired);
        tracker.Record(ContractEnding.ObjectiveFailed);

        tracker.Report(2).Should().Be(new MissionReport(ContractEnding.TimeLimitExpired, 2));
    }

    [Test]
    public void Report_WithoutAnEndingIsAWithdrawal()
    {
        new MissionTracker().Report(0).Ending.Should().Be(ContractEnding.Withdrawn);
    }
}
