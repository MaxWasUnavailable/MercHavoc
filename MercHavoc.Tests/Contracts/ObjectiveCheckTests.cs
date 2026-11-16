using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ObjectiveCheckTests
{
    private static ObjectiveCheck Survive(int seconds) =>
        ObjectiveCheck.For(new ContractObjective("hold", "Hold out", true, ObjectiveSpec.Survive(seconds)));

    private static ObjectiveCheck Reach(double radius) =>
        ObjectiveCheck.For(new ContractObjective("relay", "Reach the relay", false, ObjectiveSpec.Reach(ForcePlacement.Sectors, radius)));

    private static ObjectiveCheck Destroy() =>
        ObjectiveCheck.For(new ContractObjective("mark", "Assassinate the foreman", true, ObjectiveSpec.Destroy("target-squad")));

    private static ObjectiveInput Tally(TargetTally targets) => new(1, null) { Targets = targets };

    [Test]
    public void Survive_CountsDownAndCompletesOnceItsTimeIsHeld()
    {
        var check = Survive(120);
        check.Label.Should().Be("Hold out 2:00");

        check.Update(new ObjectiveInput(30.5, null));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Hold out 1:30", Progress = 30, Quota = 120 });

        check.Update(new ObjectiveInput(89.5, null));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Label = "Hold out 0:00", Progress = 120 });
    }

    [Test]
    public void Reach_CompletesOnceThePlayersUnitIsWithinTheRadius()
    {
        var check = Reach(25);
        check.Should().BeEquivalentTo(new { Label = "Reach the relay", Progress = 0, Quota = 1 });

        check.Update(new ObjectiveInput(1, null));
        check.Update(new ObjectiveInput(1, 40));
        check.State.Should().Be(ObjectiveCheckState.Active);

        check.Update(new ObjectiveInput(1, 24));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 1 });
    }

    [Test]
    public void Destroy_CountsTheTargetsAndCompletesOnceEveryFieldedOneIsDestroyed()
    {
        var check = Destroy();

        check.Update(new ObjectiveInput(1, null));
        check.Update(Tally(new TargetTally(0, 0)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Assassinate the foreman", Progress = 0, Quota = 0 });

        check.Update(Tally(new TargetTally(2, 1)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 1, Quota = 2 });

        check.Update(Tally(new TargetTally(2, 2)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 2, Quota = 2 });
    }

    [Test]
    public void Destroy_FailsOnceATargetEscapes_OrWhenTheTargetsCantBeFielded()
    {
        var escaped = Destroy();
        var unfieldable = Destroy();

        escaped.Update(Tally(new TargetTally(2, 1, Escaped: 1)));
        unfieldable.Update(Tally(new TargetTally(0, 0, Unfieldable: true)));

        escaped.State.Should().Be(ObjectiveCheckState.Failed);
        unfieldable.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void PickPlace_IsSeededAndKeepsAwayFromThePlayersUnit()
    {
        Vector2[] places = [new(0, 0), new(500, 0), new(0, 600), new(-700, 0)];

        var picks = Enumerable.Range(0, 40).Select(n => ObjectivePlaces.Pick(places, new Vector2(10, 10), $"c-{n}/relay")).ToList();

        picks.Should().NotContain(0);
        picks.Distinct().Should().HaveCount(3);
        ObjectivePlaces.Pick(places, new Vector2(10, 10), "c-1/relay").Should().Be(picks[1]);
        ObjectivePlaces.Pick(places, null, "c-1/relay").Should().BeInRange(0, 3);
    }
}
