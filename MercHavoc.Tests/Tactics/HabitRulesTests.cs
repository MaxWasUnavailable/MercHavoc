using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Tactics;
using NUnit.Framework;

namespace MercHavoc.Tests.Tactics;

[TestFixture]
public class HabitRulesTests
{
    [Test]
    public void Toughest_OfSeveral_IsTheNearestOfThoseThatTakeAboutTheMost() =>
        Toughest.Of([(300f, 20f), (950f, 50f), (1000f, 60f)]).Should().Be(1);

    [Test]
    public void Toughest_AmongEquals_IsNone()
    {
        Toughest.Of([(300f, 20f), (310f, 50f)]).Should().BeNull();
        Toughest.Of([]).Should().BeNull();
    }

    [Test]
    public void LostTarget_IsWhereItWasLastSeen_UntilTheTimeIsUp()
    {
        var lost = new LostTarget();
        lost.At(0f, 3f).Should().BeNull();

        lost.See(new Vector2(4f, 5f), 10f);

        lost.At(12.9f, 3f).Should().Be(new Vector2(4f, 5f));
        lost.At(13.1f, 3f).Should().BeNull();
    }

    [Test]
    public void LostTarget_Destroyed_IsNotFiredOn()
    {
        var lost = new LostTarget();
        lost.See(new Vector2(4f, 5f), 10f);

        lost.Forget();

        lost.At(10.5f, 3f).Should().BeNull();
    }
}
