using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionHitSplitTests
{
    [Test]
    public void Of_PutsMostOfAHitOnAnIntactSection()
    {
        var split = SectionHitSplit.Of(100, SectionDefinition.DefaultPassThrough, sectionDestroyed: false);

        split.Section.Should().BeApproximately(90, 1e-9);
        split.Hull.Should().BeApproximately(10, 1e-9);
    }

    [Test]
    public void Of_PassesTheWholeHitThroughADestroyedSection() =>
        SectionHitSplit.Of(100, SectionDefinition.DefaultPassThrough, sectionDestroyed: true).Should().Be(new SectionHitSplit(0, 100));
}
