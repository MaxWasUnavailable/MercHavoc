using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EscortReadoutTests
{
    [Test]
    public void Line_GivesTheOrderTheCountsAndTheDistanceToGo()
    {
        EscortReadout.Line(true, 1, 3, 0, 240).Should().Be("Coming · Home 1/3  Lost 0 · 240m");
        EscortReadout.Line(false, 0, 2, 1, null).Should().Be("Waiting · Home 0/2  Lost 1");
    }

    [Test]
    public void DamageFlash_FlashesForAWhileAfterHealthDrops_AndNotOnTheFirstReading()
    {
        var flash = new DamageFlash();

        flash.Update(0, 1.0).Should().BeFalse();
        flash.Update(1, 0.9).Should().BeTrue();
        flash.Update(1 + DamageFlash.Seconds - 0.1, 0.9).Should().BeTrue();
        flash.Update(1 + DamageFlash.Seconds + 0.1, 0.9).Should().BeFalse();
    }
}
