using FluentAssertions;
using MercHavoc.Common.Gui;

namespace MercHavoc.Tests.Gui;

public class LabelMatchTests
{
    private static readonly string[] Labels = ["Close", "Accept contract", "close", "Accept"];

    [Test]
    public void Find_ReturnsExactMatchesIgnoringCase_WhenThereAreAny()
    {
        LabelMatch.Find(Labels, "accept").Should().Equal(3);
        LabelMatch.Find(Labels, "CLOSE").Should().Equal(0, 2);
    }

    [Test]
    public void Find_FallsBackToPrefixMatches_WithoutAnExactOne()
    {
        LabelMatch.Find(Labels, "Acc").Should().Equal(1, 3);
    }

    [Test]
    public void Find_ReturnsNothing_WhenNoLabelMatches()
    {
        LabelMatch.Find(Labels, "Repair").Should().BeEmpty();
    }
}
