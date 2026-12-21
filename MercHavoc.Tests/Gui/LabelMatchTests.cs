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

    [Test]
    public void Name_TakesATrailingNumberAsTheIndex_WhenNoLabelStartsWithAllTheWords()
    {
        LabelMatch.Name(Labels, ["Accept", "contract", "1"]).Should().Be(("Accept contract", 1));
    }

    [Test]
    public void Name_KeepsATrailingNumberInTheLabel_WhenALabelStartsWithAllTheWords()
    {
        LabelMatch.Name(["Outfit 01", "Outfit 02"], ["Outfit", "02"]).Should().Be(("Outfit 02", 0));
    }
}
