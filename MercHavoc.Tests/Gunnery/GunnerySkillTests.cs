using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class GunnerySkillTests
{
    [Test]
    public void EveryLevel_AimsSteadierReactsFasterAndLeadsNoLessThanTheOneBelow()
    {
        var levels = Enumerable.Range(GunnerySkill.MinLevel, GunnerySkill.MaxLevel).Select(GunnerySkill.Of).ToList();

        levels.Should().HaveCount(4);
        levels.Select(level => level.Wander).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
        levels.Select(level => level.Reaction).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
        levels.Select(level => level.Lead).Should().BeInAscendingOrder().And.OnlyContain(lead => lead >= 0f && lead <= 1f);
    }

    [TestCase(0)]
    [TestCase(5)]
    public void Of_RefusesALevelThereIsNot(int level) =>
        FluentActions.Invoking(() => GunnerySkill.Of(level)).Should().Throw<ArgumentOutOfRangeException>();
}
