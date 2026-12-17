using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class GridFallbackTests
{
    private GridFallback _fallback = null!;

    [SetUp]
    public void SetUp() => _fallback = new GridFallback(3, 10f);

    [Test]
    public void Strike_FallsBackFromTheThirdStrikeOnForAWhile()
    {
        _fallback.Strike(0f, 1);
        _fallback.Strike(2f, 2);
        _fallback.IsActive(2f).Should().BeFalse();

        _fallback.Strike(4f, 3);

        _fallback.IsActive(4f).Should().BeTrue();
        _fallback.IsActive(13.9f).Should().BeTrue();
        _fallback.IsActive(14f).Should().BeFalse();
    }

    [Test]
    public void Strike_AFurtherStrikeKeepsTheFallbackLonger()
    {
        _fallback.Strike(0f, 3);
        _fallback.Strike(8f, 4);

        _fallback.IsActive(17f).Should().BeTrue();
    }

    [Test]
    public void Reset_EndsTheFallback()
    {
        _fallback.Strike(0f, 3);

        _fallback.Reset();

        _fallback.IsActive(1f).Should().BeFalse();
    }
}
