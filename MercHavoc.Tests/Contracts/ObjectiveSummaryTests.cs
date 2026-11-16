using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ObjectiveSummaryTests
{
    [Test]
    public void Lines_MergeDuplicatesOfTheSameKind()
    {
        ContractObjective[] objectives =
        [
            new("a1", "Destroy Target", true),
            new("a2", "Destroy Target", true),
            new("b1", "Elimination", false),
            new("b2", "Elimination", false),
            new("c1", "Destroy Target", false),
            new("d1", "Escort", true)
        ];

        ObjectiveSummary.Lines(objectives).Should().Equal(
            new ObjectiveLine("Destroy Target ×2", true),
            new ObjectiveLine("Elimination ×2", false),
            new ObjectiveLine("Destroy Target", false),
            new ObjectiveLine("Escort", true));
    }
}
