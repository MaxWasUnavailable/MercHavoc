using FluentAssertions;
using MercHavoc.Common.Units;

namespace MercHavoc.Tests.Units;

public class UnitSidesTests
{
    [Test]
    public void EachSide_IsOnItsOwnLayer_AndFightsTheOther()
    {
        UnitSide.Player.Layer().Should().Be(6);
        UnitSide.Player.OpposingLayer().Should().Be(9);
        UnitSide.Enemy.Layer().Should().Be(9);
        UnitSide.Enemy.OpposingLayer().Should().Be(6);
    }

    [TestCase(6, UnitSide.Player)]
    [TestCase(9, UnitSide.Enemy)]
    [TestCase(0, null)]
    [TestCase(7, null)]
    public void OfLayer_GivesTheSideOfAUnitLayer(int layer, UnitSide? expected) =>
        UnitSides.OfLayer(layer).Should().Be(expected);

    [TestCase(6, 9)]
    [TestCase(9, 6)]
    [TestCase(7, 10)]
    [TestCase(10, 7)]
    [TestCase(0, 0)]
    [TestCase(8, 8)]
    [TestCase(20, 20)]
    public void SwapLayer_SwapsUnitAndProjectileLayers_AndKeepsTheRest(int layer, int expected) =>
        UnitSides.SwapLayer(layer).Should().Be(expected);

    [TestCase(1 << 9, 1 << 6)]
    [TestCase((1 << 0) | (1 << 9) | (1 << 15), (1 << 0) | (1 << 6) | (1 << 15))]
    [TestCase((1 << 6) | (1 << 9), (1 << 6) | (1 << 9))]
    [TestCase(1 << 10, 1 << 7)]
    [TestCase((1 << 0) | (1 << 8), (1 << 0) | (1 << 8))]
    [TestCase(0, 0)]
    public void SwapMask_SwapsTheSideBits_AndKeepsTheRest(int mask, int expected) =>
        UnitSides.SwapMask(mask).Should().Be(expected);

    [Test]
    public void SwapMask_OfEveryLayer_KeepsEveryLayer() =>
        UnitSides.SwapMask(~0).Should().Be(~0);

    [TestCase(1 << 6, true)]
    [TestCase((1 << 0) | (1 << 10), true)]
    [TestCase((1 << 0) | (1 << 8) | (1 << 15), false)]
    public void CarriesSide_IsTrueForAMaskWithASideLayer(int mask, bool expected) =>
        UnitSides.CarriesSide(mask).Should().Be(expected);
}
