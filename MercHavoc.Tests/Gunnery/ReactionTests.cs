using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class ReactionTests
{
    private const int First = 1;
    private const int Second = 2;

    private readonly Reaction _reaction = new();

    [SetUp]
    public void StartAfresh() => _reaction.Forget();

    [Test]
    public void ANewTarget_IsFiredOnOnceTheReactionTimeIsOver()
    {
        _reaction.See(First, 10f);

        _reaction.IsOver(10.9f, 1f).Should().BeFalse();
        _reaction.IsOver(11f, 1f).Should().BeTrue();
    }

    [Test]
    public void AnotherTarget_TakesAReactionOfItsOwn()
    {
        _reaction.See(First, 10f);
        _reaction.See(Second, 12f);

        _reaction.IsOver(12.5f, 1f).Should().BeFalse();
    }

    [Test]
    public void TwoTargetsTakenInTurn_DontKeepTheVehicleFromFiring()
    {
        for (var look = 0; look < 8; look++)
            _reaction.See(look % 2 == 0 ? First : Second, 10f + look * 0.25f);

        _reaction.IsOver(11.75f, 1f).Should().BeTrue();
    }

    [Test]
    public void ATargetLostForAMoment_IsStillKnown()
    {
        _reaction.See(First, 10f);
        _reaction.See(First, 12f);

        _reaction.IsOver(12f, 1f).Should().BeTrue();
    }

    [Test]
    public void ATargetLostForLong_IsNewAgain()
    {
        _reaction.See(First, 10f);
        _reaction.See(First, 10f + Reaction.Memory + 0.1f);

        _reaction.IsOver(10f + Reaction.Memory + 0.2f, 1f).Should().BeFalse();
    }

    [Test]
    public void WithoutATarget_NothingIsFiredOn() => _reaction.IsOver(100f, 0f).Should().BeFalse();
}
