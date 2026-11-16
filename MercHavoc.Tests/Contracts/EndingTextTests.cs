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
}
