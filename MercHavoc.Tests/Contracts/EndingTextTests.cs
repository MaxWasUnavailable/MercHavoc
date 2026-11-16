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

    [TestCase(ExitReason.EnemiesStillArriving, "abandoned: enemies are still arriving")]
    [TestCase(ExitReason.ObjectivesNotDone, "abandoned: objectives not done")]
    [TestCase(ExitReason.EnemiesRemain, "abandoned: enemies remain")]
    [TestCase(ExitReason.ExtractionRequired, "abandoned: this contract ends at the extraction")]
    public void Outcome_SaysWhyAnExitAbandoned(ExitReason reason, string outcome)
    {
        EndingText.Outcome(ContractEnding.Withdrawn, reason).Should().Be(outcome);
    }
}
