using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ObjectiveTaskTests
{
    private static readonly ForcePlacement Place = new(ForcePlacementKind.WaveArea);

    private static readonly ObjectiveSpec[] Specs =
    [
        ObjectiveSpec.Protecting(new ProtectTerms(1)),
        new(ObjectiveKind.Escort),
        ObjectiveSpec.Destroy(),
        ObjectiveSpec.Reach(Place),
        ObjectiveSpec.Recover(Place, "Deliver", ObjectiveSpec.DefaultDelivery),
        ObjectiveSpec.Work(Place, 2, 5),
        ObjectiveSpec.Survive(60),
        ObjectiveSpec.Spare("crew", 1)
    ];

    [TestCase(ObjectiveKind.Protect, ObjectiveTask.Defend)]
    [TestCase(ObjectiveKind.Escort, ObjectiveTask.Defend)]
    [TestCase(ObjectiveKind.Destroy, ObjectiveTask.Attack)]
    [TestCase(ObjectiveKind.Reach, ObjectiveTask.Move)]
    [TestCase(ObjectiveKind.Recover, ObjectiveTask.Use)]
    [TestCase(ObjectiveKind.Work, ObjectiveTask.Use)]
    [TestCase(ObjectiveKind.Survive, null)]
    [TestCase(ObjectiveKind.Spare, null)]
    public void Of_AnAddedObjective_IsTheTaskOfItsKind(ObjectiveKind kind, ObjectiveTask? task) =>
        Task(Specs.Single(s => s.Kind == kind)).Should().Be(task);

    [TestCase("Destroy SAM", ObjectiveTask.Attack)]
    [TestCase("Elimination", ObjectiveTask.Attack)]
    [TestCase("Collect Materials", ObjectiveTask.Use)]
    [TestCase("Escort Tortoise", ObjectiveTask.Defend)]
    public void Of_AMissionsOwnObjective_IsTheTaskOfItsType(string typeName, ObjectiveTask task) => Task(null, typeName).Should().Be(task);

    [Test]
    public void Of_ThePiecesBeyondAShare_IsTheTaskOfTheirObjective()
    {
        var rest = new ContractObjective("rest", "Collect more materials", false, ObjectiveSpec.Beyond(new RestTerms("materials", new ObjectiveShare(8, 5))));

        ObjectiveTasks.Of(rest, id => id == "materials" ? "Collect Materials" : null).Should().Be(ObjectiveTask.Use);
    }

    private static ObjectiveTask? Task(ObjectiveSpec? spec, string? typeName = null) =>
        ObjectiveTasks.Of(new ContractObjective("objective", "Objective", true, spec), _ => typeName);
}
