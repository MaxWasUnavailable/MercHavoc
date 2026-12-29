using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class AimWanderTests
{
    private const float Frame = 0.02f;

    private static readonly float[] Minute = Enumerable.Range(0, 3000).Select(frame => frame * Frame).ToArray();

    [Test]
    public void At_StaysWithinItsBoundsAndGoesToBothSidesAlike()
    {
        var offsets = Minute.Select(time => AimWander.At(3, time)).ToList();

        offsets.Should().OnlyContain(offset => offset >= -1f && offset <= 1f);
        offsets.Average().Should().BeApproximately(0f, 0.05f);
        offsets.Max().Should().BeGreaterThan(0.8f);
        offsets.Min().Should().BeLessThan(-0.8f);
    }

    [Test]
    public void At_DriftsRatherThanJumps() =>
        Minute.Skip(1).Max(time => Math.Abs(AimWander.At(3, time) - AimWander.At(3, time - Frame))).Should().BeLessThan(0.1f);

    [Test]
    public void At_IsAnotherWayForEveryGun() =>
        Minute.Average(time => Math.Abs(AimWander.At(3, time) - AimWander.At(4, time))).Should().BeGreaterThan(0.2f);
}
