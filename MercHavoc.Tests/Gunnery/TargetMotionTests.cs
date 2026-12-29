using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class TargetMotionTests
{
    private const int Target = 1;
    private const float Frame = 0.02f;

    private static readonly Vector2 Right = new(6f, 0f);

    private TargetMotion _motion = null!;
    private Vector2 _at;
    private float _time;

    [SetUp]
    public void StartAfresh()
    {
        _motion = new TargetMotion();
        _at = Vector2.Zero;
        _time = 10f;
    }

    [Test]
    public void Velocity_IsThatOfATargetThatKeepsItsWay()
    {
        Watch(Target, Right, 1f);

        _motion.Velocity.X.Should().BeApproximately(6f, 0.01f);
        _motion.Velocity.Y.Should().BeApproximately(0f, 0.01f);
    }

    [Test]
    public void Velocity_FollowsATargetThatTurnsRound()
    {
        Watch(Target, Right, 1f);
        Watch(Target, -Right, Frame);
        _motion.Velocity.X.Should().BePositive("a turn isn't seen at once");
        Watch(Target, -Right, 1f);

        _motion.Velocity.X.Should().BeApproximately(-6f, 0.1f);
    }

    [Test]
    public void Velocity_OfANewTarget_OwesNothingToTheLastOne()
    {
        Watch(Target, Right, 1f);
        _at = new Vector2(50f, 0f);
        Watch(2, Vector2.Zero, 2f * Frame);

        _motion.Velocity.Should().Be(Vector2.Zero);
    }

    [Test]
    public void Velocity_OfATargetSeenAgainElsewhere_IsNoJump()
    {
        Watch(Target, Vector2.Zero, 1f);
        _time += 2f;
        _at = new Vector2(80f, 0f);
        Watch(Target, Vector2.Zero, 2f * Frame);

        _motion.Velocity.Should().Be(Vector2.Zero);
    }

    private void Watch(int target, Vector2 velocity, float seconds)
    {
        for (var passed = 0f; passed < seconds - Frame / 2f; passed += Frame)
        {
            _time += Frame;
            _at += velocity * Frame;
            _motion.See(target, _at, _time);
        }
    }
}
