using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class FacedOpponentTests
{
    private const string First = "first";
    private const string Second = "second";

    private const float Memory = 4f;

    private readonly FacedOpponent<string> _faced = new(Memory);

    [SetUp]
    public void SetUp() => _faced.Forget();

    [Test]
    public void Choose_TakesTheNearestAndKeepsItWhileAnotherIsOnlyALittleNearer()
    {
        _faced.Choose(0f, [(Second, 50f), (First, 40f)]).Should().Be(First);

        _faced.Choose(1f, [(First, 45f), (Second, 40f)]).Should().Be(First);
        _faced.Choose(2f, [(First, 45f), (Second, 30f)]).Should().Be(Second);
    }

    [Test]
    public void Choose_KeepsOneOutOfSightForItsMemory()
    {
        _faced.Choose(0f, [(First, 40f)]);

        _faced.Choose(Memory - 0.1f, [(Second, 20f)]).Should().Be(First);
        _faced.Choose(Memory, [(Second, 20f)]).Should().Be(Second);
        _faced.Choose(2f * Memory, []).Should().BeNull();
    }

    [Test]
    public void Choose_WithoutAMemoryDropsOneOutOfSightAtOnce()
    {
        var engaged = new FacedOpponent<string>(memory: 0f);
        engaged.Choose(0f, [(First, 40f)]);

        engaged.Choose(0f, [(Second, 60f)]).Should().Be(Second);
        engaged.Choose(0.5f, []).Should().BeNull();
    }

    [Test]
    public void Choose_TakesAnotherAtOnceForOneForgotten()
    {
        _faced.Choose(0f, [(First, 40f)]);

        _faced.Forget();

        _faced.Choose(0.1f, [(Second, 60f)]).Should().Be(Second);
    }
}
