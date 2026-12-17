using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class StuckForGoodTests
{
    private readonly StuckForGood _watch = new(3, 5f);

    [Test]
    public void Strike_TellsOnceWhenTheStrikesStayInOnePlace()
    {
        _watch.Strike(0f, 0f).Should().BeFalse();
        _watch.Strike(1f, 1f).Should().BeFalse();
        _watch.Strike(-2f, 1f).Should().BeTrue();
        _watch.Strike(0f, 0f).Should().BeFalse();
    }

    [Test]
    public void Strike_AStrikeElsewhereCountsAfresh()
    {
        _watch.Strike(0f, 0f);
        _watch.Strike(1f, 0f);

        _watch.Strike(10f, 0f).Should().BeFalse();
        _watch.Strike(11f, 0f).Should().BeFalse();
        _watch.Strike(12f, 0f).Should().BeTrue();
    }

    [Test]
    public void Reset_CountsAfresh()
    {
        _watch.Strike(0f, 0f);
        _watch.Strike(0f, 0f);
        _watch.Reset();

        _watch.Strike(0f, 0f).Should().BeFalse();
        _watch.Strike(0f, 0f).Should().BeFalse();
        _watch.Strike(0f, 0f).Should().BeTrue();
    }
}
