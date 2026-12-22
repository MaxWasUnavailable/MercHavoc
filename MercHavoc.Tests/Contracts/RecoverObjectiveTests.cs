using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class RecoverObjectiveTests
{
    private const string Recover =
        """{ "id": "cargo", "kind": "recover", "label": "Recover cargo", "deliverLabel": "Deliver cargo", "required": false, "place": "waveArea" }""";

    private static readonly ForcePlacement WaveArea = new(ForcePlacementKind.WaveArea);

    private static string WithRecover(string objective) => ContractFixtures.WithObjectiveKinds
        .Replace("""{ "id": "Obj_Elimination", "label": "Elimination", "required": false },""", objective + ",");

    [Test]
    public void Check_SwitchesToDeliverOncePickedUpAndCompletesAtTheDeliveryPoint()
    {
        var check = ObjectiveCheck.For(new ContractObjective("cargo", "Recover cargo", true,
            ObjectiveSpec.Recover(WaveArea, "Deliver cargo", ObjectiveSpec.DefaultDelivery, 25)));
        check.Should().BeEquivalentTo(new { Label = "Recover cargo", Progress = 0, Quota = 1 });

        check.Update(new ObjectiveInput(1, 10) { Carried = false });
        check.Update(new ObjectiveInput(1, null) { Carried = true });
        check.Update(new ObjectiveInput(1, 40) { Carried = true });

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Deliver cargo", Progress = 0 });

        check.Update(new ObjectiveInput(1, 24) { Carried = true });

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Label = "Deliver cargo", Progress = 1 });
    }

    [Test]
    public void PickCargo_KeepsTheCargoAwayFromItsDeliveryPointAndThePlayersUnit()
    {
        Vector2[] places = [new(0, 0), new(300, 0), new(0, 400), new(500, 80), new(500, 119)];
        Vector2[] exit = [new(500, 0)];

        var picks = Enumerable.Range(0, 40).Select(n => ObjectivePlaces.PickCargo(places, exit, new Vector2(10, 10), $"c-{n}/cargo")).ToList();

        picks.Distinct().Should().BeEquivalentTo([1, 2]);
        ObjectivePlaces.PickCargo(places, exit, new Vector2(10, 10), "c-1/cargo").Should().Be(picks[1]);
    }

    [Test]
    public void PickCargo_TakesThePlaceFarthestFromTheDeliveryWhenNoneIsFarEnough()
    {
        Vector2[] places = [new(500, 80), new(400, 0), new(500, 20)];

        Enumerable.Range(0, 40).Select(n => ObjectivePlaces.PickCargo(places, [new Vector2(500, 0)], new Vector2(400, 0), $"c-{n}/cargo"))
            .Should().OnlyContain(i => i == 1);
    }

    [Test]
    public void PickCargo_LeavesADeliveryPointFarEnoughWhereThereAreSeveral()
    {
        Vector2[] places = [new(0, 0), new(100, 0), new(200, 0)];

        foreach (var seed in Enumerable.Range(0, 40).Select(n => $"c-{n}/cargo"))
        {
            var cargo = places[ObjectivePlaces.PickCargo(places, places, null, seed)];

            Vector2.Distance(cargo, places[ObjectivePlaces.PickDelivery(places, cargo, 30, seed)])
                .Should().BeGreaterThanOrEqualTo(ObjectivePlaces.MinDeliveryDistance);
        }
    }

    [Test]
    public void PickDelivery_SkipsPlacesWithinTheRadiusOfTheCargoAndTakesTheFarthestWhenAllAre()
    {
        Vector2[] places = [new(10, 0), new(300, 0)];

        ObjectivePlaces.PickDelivery(places, Vector2.Zero, 30, "c-1/cargo/deliver").Should().Be(1);
        ObjectivePlaces.PickDelivery([new Vector2(10, 0), new Vector2(0, 20), new Vector2(5, 0)], Vector2.Zero, 30, "c-1/cargo/deliver").Should().Be(1);
    }

    [Test]
    public void Parse_ReadsARecoverObjectiveDeliveredToTheExtractionByDefault()
    {
        var file = ContractFixtures.Parse(WithRecover(Recover));

        file.Errors.Should().BeEmpty();
        file.Content!.Template("hold-the-town")!.Objectives[0].Should().Be(new ObjectiveOption("cargo", "Recover cargo", false,
            ObjectiveSpec.Recover(WaveArea, "Deliver cargo", ObjectiveSpec.DefaultDelivery, ObjectiveSpec.DefaultRadius)));
    }

    [Test]
    public void Parse_ReportsARecoverObjectiveWithoutPlaceOrDeliverLabel()
    {
        var json = WithRecover(Recover.Replace("\"deliverLabel\": \"Deliver cargo\", ", "").Replace("\"waveArea\"", "\"nearPlayer\""))
            .Replace("\"label\": \"Hold out\", \"required\": true, \"seconds\": 180",
                "\"label\": \"Hold out\", \"required\": true, \"seconds\": 180, \"deliverTo\": \"nearExtraction\"");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().HaveCount(3)
            .And.Contain(e => e.Contains("'cargo'") && e.Contains("deliverLabel"))
            .And.Contain(e => e.Contains("'cargo'") && e.Contains("nearPlayer"))
            .And.Contain(e => e.Contains("'hold'") && e.Contains("deliverTo"));
    }
}
