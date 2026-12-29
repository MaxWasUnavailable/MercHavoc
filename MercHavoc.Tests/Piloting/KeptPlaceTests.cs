using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Piloting;
using NUnit.Framework;

namespace MercHavoc.Tests.Piloting;

[TestFixture]
public class KeptPlaceTests
{
    private static readonly Vector2 Given = new(10f, 0f);

    [Test]
    public void For_NearThePlaceGiven_KeepsToIt()
    {
        var kept = new KeptPlace();

        kept.For(new Vector2(12f, 0f), Given).Should().Be(Given);
        kept.For(new Vector2(14f, 0f), Given).Should().Be(Given);
        kept.Keeps(Given).Should().BeTrue();
    }

    [Test]
    public void For_FarFromThePlaceGiven_KeepsToWhereItStands()
    {
        var kept = new KeptPlace();

        kept.For(new Vector2(20f, 0f), Given).Should().Be(new Vector2(20f, 0f));
    }

    [Test]
    public void Keeps_PlaceGivenAnew_IsFalse()
    {
        var kept = new KeptPlace();
        kept.For(Given, Given);

        kept.Keeps(Given + new Vector2(4f, 0f)).Should().BeFalse();
        kept.For(Given, Given + new Vector2(4f, 0f)).Should().Be(Given + new Vector2(4f, 0f));
    }

    [Test]
    public void Keeps_AfterLeaving_IsFalse()
    {
        var kept = new KeptPlace();
        kept.For(Given, Given);

        kept.Leave();

        kept.Keeps(Given).Should().BeFalse();
    }
}
