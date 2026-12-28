using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EscortReadoutTests
{
    [Test]
    public void Line_GivesTheOrderTheCountsAndTheDistanceToGo()
    {
        EscortReadout.Line(EscortMove.Coming, 1, 3, 0, 240).Should().Be("Coming · Home 1 of 3  Lost 0 · 240m");
        EscortReadout.Line(EscortMove.Waiting, 0, 2, 1, null).Should().Be("Waiting · Home 0 of 2  Lost 1");
        EscortReadout.Line(EscortMove.Stranded, 0, 3, 0, 410).Should().Be("Stranded · Home 0 of 3  Lost 0 · 410m");
    }

    [Test]
    public void Of_TwoGroups_IsTheMostHeldBack()
    {
        EscortReadout.Of(EscortMove.Coming, EscortMove.Waiting).Should().Be(EscortMove.Waiting);
        EscortReadout.Of(EscortMove.Stranded, EscortMove.Waiting).Should().Be(EscortMove.Stranded);
        EscortReadout.Of(EscortMove.Coming, EscortMove.Coming).Should().Be(EscortMove.Coming);
    }

    [Test]
    public void DamageFlash_FlashesForAWhileAfterAHit_AndNotOnTheFirstReading()
    {
        var flash = new DamageFlash();

        flash.Update(0, 2).Should().BeFalse();
        flash.Update(1, 3).Should().BeTrue();
        flash.Update(1 + DamageFlash.Seconds - 0.1, 3).Should().BeTrue();
        flash.Update(1 + DamageFlash.Seconds + 0.1, 3).Should().BeFalse();
    }
}
