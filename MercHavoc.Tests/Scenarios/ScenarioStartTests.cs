using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Scenarios;
using MercHavoc.Tests.Pilots;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Scenarios;

public class ScenarioStartTests
{
    private const string Hover = "hover-guid";

    private static readonly UnitSpec Creaker = Unit("Creaker", Mech, 0.55);
    private static readonly UnitSpec Tagalong = Unit("Tagalong", Scout, 0.7);

    private static UnitSpec Unit(string name, string chassis, double condition) => new(name, chassis, condition, [], []);

    private static ChassisKind? KindOf(UnitSpec unit) => unit.Chassis switch
    {
        Mech => ChassisKind.Mech,
        Scout => ChassisKind.Vehicle,
        Hover => ChassisKind.Hover,
        _ => null
    };

    private static ScenarioPick<UnitSpec> Pick(int count, params UnitSpec[] options) => new(count, options.Select(unit => new PickOption<UnitSpec>(unit)).ToList());

    private static StartingScenario Scenario(ScenarioPick<UnitSpec>[] units, params ScenarioPick<GearStock>[] gear) => new("lot", "Lot", "", 1000, units, gear);

    [Test]
    public void Preview_ListsFixedUnitsAndARandomRowPerDrawnUnit()
    {
        var scenario = Scenario([Creaker, Pick(2, Unit("A", Mech, 0.6), Unit("B", Mech, 0.45), Unit("C", Mech, 0.5))]);

        var start = ScenarioStart.Preview(scenario, KindOf);

        start.Units.Should().HaveCount(3);
        start.Units[0].Should().BeEquivalentTo(new { Unit = Creaker, Label = "Creaker", MinCondition = 0.55, MaxCondition = 0.55, IsRandom = false });
        start.Units.Skip(1).Should().AllBeEquivalentTo(new { Unit = (UnitSpec?)null, Label = "Random Walker", MinCondition = 0.45, MaxCondition = 0.6, IsRandom = true });
        start.Units.Should().OnlyContain(unit => !unit.Drawn);
    }

    [TestCase(new[] { Scout, Scout }, "Random Vehicle")]
    [TestCase(new[] { Hover, Hover }, "Random Hover Vehicle")]
    [TestCase(new[] { Scout, Mech }, "Random Unit")]
    [TestCase(new[] { Mech, "unknown-guid" }, "Random Unit")]
    public void Preview_NamesARandomUnitByItsKind(string[] chassis, string label)
    {
        var scenario = Scenario([Pick(1, chassis.Select(id => Unit(id, id, 1)).ToArray())]);

        ScenarioStart.Preview(scenario, KindOf).Units.Single().Label.Should().Be(label);
    }

    [Test]
    public void Preview_ListsFixedGearAndOneRandomRowPerGearPick()
    {
        var pick = new ScenarioPick<GearStock>(2, [new PickOption<GearStock>(new GearStock(Gun, 1)), new PickOption<GearStock>(new GearStock(Cannon, 2)),
            new PickOption<GearStock>(new GearStock(Rocket, 1))]);
        var scenario = Scenario([Creaker], new GearStock(Plate, 2), pick);

        var gear = ScenarioStart.Preview(scenario, KindOf).Gear;

        gear.Should().Equal(new StartGear(Plate, 2), new StartGear(null, 2));
        gear.Select(row => row.IsRandom).Should().Equal(false, true);
    }

    [Test]
    public void Drawn_ListsTheRolledStartWithWhatThePicksDrew()
    {
        var gear = new ScenarioPick<GearStock>(1, [new PickOption<GearStock>(new GearStock(Gun, 1)), new PickOption<GearStock>(new GearStock(Cannon, 2))]);
        var scenario = Scenario([Tagalong, Pick(1, Creaker, Unit("B", Mech, 0.45))], new GearStock(Plate, 1), gear);
        var roll = scenario.Roll(5);

        var start = ScenarioStart.Drawn(roll, []);

        start.Units.Select(unit => (unit.Unit, unit.Drawn)).Should().Equal((roll.Units[0], false), (roll.Units[1], true));
        start.Units[1].Should().BeEquivalentTo(new { MinCondition = roll.Units[1].Condition, MaxCondition = roll.Units[1].Condition, IsRandom = false });
        start.Gear.Select(row => (row.Item, row.Count, row.Drawn)).Should().Equal((Plate, 1, false), (roll.Gear[1].Item, roll.Gear[1].Count, true));
    }

    [Test]
    public void DamagedSections_AreListed_AndCountedWhileAPickIsntDrawn()
    {
        var pick = new ScenarioPick<string>(2, [new("sensors"), new("comms"), new("artillery")]);
        var scenario = Scenario([Creaker]) with { Damaged = ["catapults", pick] };
        var roll = scenario.Roll(5);

        ScenarioStart.Preview(scenario, KindOf).Damaged.Should().Equal(new StartDamage("catapults", 1), new StartDamage(null, 2));
        ScenarioStart.Drawn(roll, []).Damaged.Should().Equal(new StartDamage("catapults", 1), new StartDamage(roll.Damaged[1], 1, true), new StartDamage(roll.Damaged[2], 1, true));
        ScenarioStart.Preview(Scenario([Creaker]), KindOf).Damaged.Should().BeEmpty();
    }

    [Test]
    public void FoundingPilots_AreListedByTheirSkills_AndByNameOnceDrawn()
    {
        var scenario = Scenario([Creaker]) with { Pilots = [PilotFixtures.Founding] };
        var pilots = PilotFixtures.Outfit(pilots: PilotFixtures.Founding).Pilots.Pilots;

        ScenarioStart.Preview(scenario, KindOf).Pilots.Should().Equal(new StartPilot(null, PilotFixtures.Founding));
        ScenarioStart.Drawn(scenario.Roll(5), pilots).Pilots.Should().Equal(new StartPilot(pilots.Single().Profile, PilotFixtures.Founding));
    }
}
