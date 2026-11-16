using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class ExplosionHitFilterTests
{
    private readonly object _vehicle = new();
    private readonly object _other = new();

    [Test]
    public void Route_LetsEveryHitThroughOutsideAnExplosion()
    {
        var filter = new ExplosionHitFilter();

        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.Full);
        filter.Route(_vehicle, sectionHit: true).Should().Be(HitRoute.Full);
    }

    [Test]
    public void Route_DamagesTheVehicleOncePerExplosion()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();

        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.Full);
        filter.Route(_vehicle, sectionHit: true).Should().Be(HitRoute.SectionOnly);
        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.Skip);
        filter.Route(_other, sectionHit: true).Should().Be(HitRoute.Full);

        filter.End();
        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.Full);
    }

    [Test]
    public void Route_GivesTheHullShareOncePerExplosionAfterASectionHit()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();

        filter.Route(_vehicle, sectionHit: true).Should().Be(HitRoute.Full);
        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.HullShareOnly);
        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.Skip);
    }

    [Test]
    public void Route_TracksNestedExplosionsSeparately()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();
        filter.Route(_vehicle, sectionHit: false);

        filter.Begin();
        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.Full);
        filter.End();

        filter.Route(_vehicle, sectionHit: false).Should().Be(HitRoute.Skip);
    }
}
