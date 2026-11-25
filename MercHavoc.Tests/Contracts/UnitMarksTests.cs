using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class UnitMarksTests
{
    private static readonly MarkReveal Reveal = new(4, 90);

    private static MarkedUnit Unit(int id, float x) => new(id, new Vector2(x, 0));

    [TestCase(1)]
    [TestCase(3)]
    public void Update_MarksEveryLivingUnitBelowTheRevealsDifficulty(int difficulty) =>
        new UnitMarks(Reveal, difficulty).Update([Unit(1, 500), Unit(2, 600)], [Vector2.Zero], (_, _) => false).Should().Equal(1, 2);

    [Test]
    public void Update_MarksEveryLivingUnitWithoutAReveal() =>
        new UnitMarks(null, 8).Update([Unit(1, 500)], [], (_, _) => false).Should().Equal(1);

    [Test]
    public void Update_MarksAUnitOnceAnyUnitOfTheSquadHasItUpCloseAndInSight()
    {
        var marks = new UnitMarks(Reveal, 4);

        marks.Update([Unit(1, 91), Unit(2, 80)], [Vector2.Zero], (_, _) => false).Should().BeEmpty();
        marks.Update([Unit(1, 91), Unit(2, 80)], [Vector2.Zero], (_, _) => true).Should().Equal(2);
        marks.Update([Unit(1, 91), Unit(2, 80)], [Vector2.Zero, new Vector2(170, 0)], (from, _) => from.X > 100).Should().Equal(1, 2);
    }

    [Test]
    public void Update_AsksForSightOnlyOfUnitsUpCloseThatArentMarked()
    {
        var marks = new UnitMarks(Reveal, 4);
        var asked = new List<float>();

        for (var i = 0; i < 2; i++)
            marks.Update([Unit(1, 80), Unit(2, 91)], [Vector2.Zero], (_, to) =>
            {
                asked.Add(to.X);
                return true;
            });

        asked.Should().Equal(80);
    }

    [Test]
    public void Update_KeepsAMarkUntilItsUnitIsGone()
    {
        var marks = new UnitMarks(Reveal, 4);
        marks.Update([Unit(1, 50), Unit(2, 300)], [Vector2.Zero], (_, _) => true);

        marks.Update([Unit(1, 400), Unit(2, 300)], [Vector2.Zero], (_, _) => false).Should().Equal(1);
        marks.Update([Unit(2, 300)], [Vector2.Zero], (_, _) => true).Should().BeEmpty();
    }
}
