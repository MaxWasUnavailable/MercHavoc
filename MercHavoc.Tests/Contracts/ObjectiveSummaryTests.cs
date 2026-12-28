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
            new("a1", "Destroy Target", true, null),
            new("a2", "Destroy Target", true, null),
            new("b1", "Elimination", false, null),
            new("b2", "Elimination", false, null),
            new("c1", "Destroy Target", false, null),
            new("d1", "Escort", true, null)
        ];

        ObjectiveSummary.Lines(objectives).Should().Equal(
            new ObjectiveLine("Destroy Target\u00A0×2", true),
            new ObjectiveLine("Elimination\u00A0×2", false),
            new ObjectiveLine("Destroy Target", false),
            new ObjectiveLine("Escort", true));
    }
}
