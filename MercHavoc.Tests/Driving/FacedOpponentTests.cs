using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class FacedOpponentTests
{
    private const string First = "first";
    private const string Second = "second";

    private readonly FacedOpponent<string> _faced = new();

    [SetUp]
    public void SetUp() => _faced.Forget();

    [Test]
    public void Choose_TakesTheNearestAndKeepsItWhileAnotherIsOnlyALittleNearer()
    {
        _faced.Choose(0f, [(Second, 50f), (First, 40f)]).Should().Be(First);

        _faced.Choose(1f, [(First, 45f), (Second, 35f)]).Should().Be(First);
        _faced.Choose(2f, [(First, 45f), (Second, 30f)]).Should().Be(Second);
    }

    [Test]
    public void Choose_KeepsOneOutOfSightForItsMemory()
    {
        _faced.Choose(0f, [(First, 40f)]);

        _faced.Choose(FacedOpponent<string>.Memory - 0.1f, [(Second, 20f)]).Should().Be(First);
        _faced.Choose(FacedOpponent<string>.Memory, [(Second, 20f)]).Should().Be(Second);
        _faced.Choose(2f * FacedOpponent<string>.Memory, []).Should().BeNull();
    }

    [Test]
    public void Choose_TakesAnotherAtOnceForOneForgotten()
    {
        _faced.Choose(0f, [(First, 40f)]);

        _faced.Forget();

        _faced.Choose(0.1f, [(Second, 60f)]).Should().Be(Second);
    }
}
