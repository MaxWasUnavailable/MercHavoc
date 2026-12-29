using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Piloting;

namespace MercHavoc.Tests.Piloting;

public class UnderFireTests
{
    private const float Hull = 1.5f;

    [Test]
    public void Is_TrueForAWhileAfterAHit()
    {
        var fire = new UnderFire();
        fire.Is(10f).Should().BeFalse();

        fire.Hit(10f);

        fire.Is(10f + UnderFire.Lasting).Should().BeTrue();
        fire.Is(10.1f + UnderFire.Lasting).Should().BeFalse();
    }

    [TestCase(1f, 30f, 150f, true)]
    [TestCase(1f, 30f, 60f, true)]
    [TestCase(6f, 30f, 150f, false)]
    [TestCase(1f, -5f, 150f, false)]
    [TestCase(1f, 90f, 60f, false)]
    public void See_NotesShotsThatComeAtTheVehicle(float right, float distance, float speed, bool comes)
    {
        var fire = new UnderFire();

        fire.See([new IncomingShot(new Vector2(right, distance), new Vector2(0f, -speed))], Vector2.Zero, Hull, 10f);

        fire.Is(10f).Should().Be(comes);
    }
}
