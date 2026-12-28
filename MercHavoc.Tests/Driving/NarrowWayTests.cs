using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class NarrowWayTests
{
    private readonly NarrowWay _way = new();

    [TestCase(true, true, PlaceKept.Slot)]
    [TestCase(false, true, PlaceKept.File)]
    [TestCase(false, false, PlaceKept.None)]
    public void Choose_KeepsTheSlotAndFilesOnlyWithoutIt(bool slot, bool file, PlaceKept kept)
    {
        _way.Reset();

        _way.Choose(0f, slot, file, still: false).Should().Be(kept);
    }

    [Test]
    public void Choose_GoesBackToTheSlotOnceItIsClearForAWhile()
    {
        _way.Choose(0f, false, true, false);

        _way.Choose(1f, true, true, false).Should().Be(PlaceKept.File);
        _way.Choose(1.5f, false, true, false).Should().Be(PlaceKept.File);
        _way.Choose(2f, true, true, false).Should().Be(PlaceKept.File);
        _way.Choose(2f + NarrowWay.ClearTime, true, true, false).Should().Be(PlaceKept.Slot);
    }

    [Test]
    public void Choose_StaysInTheFileWhileTheLeaderStands()
    {
        _way.Choose(0f, false, true, false);

        _way.Choose(1f, true, true, true).Should().Be(PlaceKept.File);
        _way.Choose(10f, true, true, true).Should().Be(PlaceKept.File);
        _way.Choose(11f, true, true, false).Should().Be(PlaceKept.Slot);
    }

    [Test]
    public void Choose_LeavesTheFileForTheSlotAtOnceWhenOnlyThatIsInReach()
    {
        _way.Choose(0f, false, true, false);

        _way.Choose(1f, true, false, true).Should().Be(PlaceKept.Slot);
    }
}
