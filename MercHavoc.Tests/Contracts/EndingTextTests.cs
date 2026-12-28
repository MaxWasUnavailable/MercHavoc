using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EndingTextTests
{
    [TestCase(ContractEnding.Completed, "completed")]
    [TestCase(ContractEnding.Withdrawn, "abandoned")]
    [TestCase(ContractEnding.UnitLost, "failed, unit lost")]
    public void Outcome_NamesTheEndingAsTheBannerDoes(ContractEnding ending, string outcome)
    {
        EndingText.Outcome(ending).Should().Be(outcome);
    }

    [TestCase(ExitReason.EnemiesStillArriving, "enemies still arriving")]
    [TestCase(ExitReason.ObjectivesNotDone, "objectives not done")]
    [TestCase(ExitReason.EnemiesRemain, "enemies remain")]
    [TestCase(ExitReason.ExtractionRequired, "extraction required")]
    public void Reason_SaysWhyAnExitAbandoned(ExitReason exitReason, string reason)
    {
        EndingText.Reason(ContractEnding.Withdrawn, exitReason).Should().Be(reason);
    }

    [TestCase(ContractEnding.TimeLimitExpired, "time ran out")]
    [TestCase(ContractEnding.UnitLost, "unit lost")]
    [TestCase(ContractEnding.Completed, null)]
    [TestCase(ContractEnding.Withdrawn, null)]
    public void Reason_IsOnlyGivenWhereItSaysMoreThanTheOutcome(ContractEnding ending, string? reason)
    {
        EndingText.Reason(ending, null).Should().Be(reason);
    }
}
