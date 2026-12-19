using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionHitSplitTests
{
    private const double PassThrough = SectionDefinition.DefaultPassThrough;

    [Test]
    public void Of_PutsMostOfAHitOnAnIntactSection()
    {
        var split = SectionHitSplit.Of(100, PassThrough, sectionDestroyed: false);

        split.Section.Should().BeApproximately(90, 1e-9);
        split.Hull.Should().BeApproximately(10, 1e-9);
    }

    [Test]
    public void Of_PassesTheWholeHitThroughADestroyedSection() =>
        SectionHitSplit.Of(100, PassThrough, sectionDestroyed: true, new PooledShield(25, 1)).Should().Be(new SectionHitSplit(0, 100));

    [Test]
    public void Of_GivesAHitTheShieldStopsToThePooledHealthAlone() =>
        SectionHitSplit.Of(10, PassThrough, sectionDestroyed: false, new PooledShield(25, 1)).Should().Be(new SectionHitSplit(0, 10));

    [Test]
    public void Of_SplitsWhatPassesTheShield()
    {
        var split = SectionHitSplit.Of(30, PassThrough, sectionDestroyed: false, new PooledShield(5, 1));

        split.Section.Should().BeApproximately(22.5, 1e-9);
        split.Hull.Should().BeApproximately(7.5, 1e-9);
    }

    [Test]
    public void Of_StopsAsMuchOfAHitAsTheShieldModifierAllows()
    {
        var split = SectionHitSplit.Of(20, PassThrough, sectionDestroyed: false, new PooledShield(10, 2));

        split.Section.Should().BeApproximately(13.5, 1e-9);
        split.Hull.Should().BeApproximately(6.5, 1e-9);
    }

    [Test]
    public void Of_GivesTheWholeHitToAShieldThatTheDamageTypeCannotHurt() =>
        SectionHitSplit.Of(100, PassThrough, sectionDestroyed: false, new PooledShield(1, 0)).Should().Be(new SectionHitSplit(0, 100));
}
