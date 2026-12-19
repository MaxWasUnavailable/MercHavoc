using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class ExplosionHitFilterTests
{
    private const double PassThrough = 0.1;
    private readonly object _vehicle = new();
    private readonly object _other = new();

    [Test]
    public void LetsEveryHitThroughOutsideAnExplosion()
    {
        var filter = new ExplosionHitFilter();

        filter.HullHit(_vehicle).Route.Should().Be(HitRoute.Full);
        filter.SectionHit(_vehicle, PassThrough).Route.Should().Be(HitRoute.Full);
    }

    [Test]
    public void DamagesTheVehicleOncePerExplosion()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();

        filter.HullHit(_vehicle).Should().Be(new ExplosionHit(HitRoute.Full));
        filter.SectionHit(_vehicle, PassThrough).Should().Be(new ExplosionHit(HitRoute.SectionOnly));
        filter.HullHit(_vehicle).Should().Be(new ExplosionHit(HitRoute.Skip));
        filter.SectionHit(_other, PassThrough).Should().Be(new ExplosionHit(HitRoute.Full));

        filter.End();
        filter.HullHit(_vehicle).Route.Should().Be(HitRoute.Full);
    }

    [Test]
    public void GivesTheHullTheRestOfTheHitOnceAfterASectionHit()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();

        filter.SectionHit(_vehicle, PassThrough).Should().Be(new ExplosionHit(HitRoute.Full));
        var hull = filter.HullHit(_vehicle);
        hull.Route.Should().Be(HitRoute.HullRemainder);
        hull.PooledShare.Should().BeApproximately(1 - PassThrough, 1e-9);
        filter.HullHit(_vehicle).Route.Should().Be(HitRoute.Skip);
    }

    [Test]
    public void DropsTheHullHitAfterASectionHitTheShieldStopped()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();

        filter.SectionHit(_vehicle, PassThrough, passed: 0).Route.Should().Be(HitRoute.Full);
        filter.HullHit(_vehicle).Route.Should().Be(HitRoute.Skip);
        filter.SectionHit(_vehicle, PassThrough).Should().Be(new ExplosionHit(HitRoute.SectionOnly, PassedShare: 0));
    }

    [Test]
    public void GivesLaterHitsWhatPassedTheShieldOnTheFirstHit()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();

        filter.SectionHit(_vehicle, PassThrough, passed: 0.6).Route.Should().Be(HitRoute.Full);
        filter.SectionHit(_vehicle, PassThrough).Should().Be(new ExplosionHit(HitRoute.SectionOnly, PassedShare: 0.6));
        var hull = filter.HullHit(_vehicle);
        hull.Route.Should().Be(HitRoute.HullRemainder);
        hull.PooledShare.Should().BeApproximately(0.6 * (1 - PassThrough), 1e-9);
    }

    [Test]
    public void ShieldsLaterSectionHitsByTheFirstHullHit()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();

        filter.HullHit(_vehicle, passed: 0.5).Route.Should().Be(HitRoute.Full);
        filter.SectionHit(_vehicle, PassThrough).Should().Be(new ExplosionHit(HitRoute.SectionOnly, PassedShare: 0.5));
    }

    [Test]
    public void TracksNestedExplosionsSeparately()
    {
        var filter = new ExplosionHitFilter();
        filter.Begin();
        filter.HullHit(_vehicle);

        filter.Begin();
        filter.HullHit(_vehicle).Route.Should().Be(HitRoute.Full);
        filter.End();

        filter.HullHit(_vehicle).Route.Should().Be(HitRoute.Skip);
    }
}
