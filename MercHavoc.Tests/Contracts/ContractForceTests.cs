using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class ContractForceTests
{
    [Test]
    public void IsFinite_WithBoundedReinforcementsAndRespawns()
    {
        ForceFixtures.Force(times: 3, respawn: new ForceRespawn(2, 30)).IsFinite.Should().BeTrue();
    }

    [Test]
    public void IsFinite_NotWhenAmbientOrAnythingRepeatsForever()
    {
        ForceFixtures.Force(ambient: true).IsFinite.Should().BeFalse();
        ForceFixtures.Force(times: null).IsFinite.Should().BeFalse();
        ForceFixtures.Force(respawn: new ForceRespawn(null, 30)).IsFinite.Should().BeFalse();
    }

    [Test]
    public void IsFinite_NotWhenABoundedReinforcementRespawnsForever()
    {
        var force = ForceFixtures.Force() with
        {
            Reinforcements = [new ForceReinforcement(ForceFixtures.Spawn(new ForceRespawn(null, 0)), new ForceTrigger(ForceTriggerKind.SquadmateLost), 2, 0, null)]
        };

        force.IsFinite.Should().BeFalse();
    }

    [Test]
    public void HasFiniteForce_OnlyWithAFiniteForce()
    {
        ContractFixtures.Contract().HasFiniteForce.Should().BeFalse();
        (ContractFixtures.Contract() with { Force = ForceFixtures.Force() }).HasFiniteForce.Should().BeTrue();
        (ContractFixtures.Contract() with { Force = ForceFixtures.Force(ambient: true) }).HasFiniteForce.Should().BeFalse();
    }

    [Test]
    public void Resolve_ScalesCountsFromMinimumAtDifficulty1ToMaximumAt10()
    {
        var content = ForceFixtures.Content();
        var garrison = content.Force("haven-garrison")!;

        int StartCount(int difficulty) => content.Resolve(garrison, difficulty, ["Obj_Radar"], new SeededRandom(difficulty))!.Start.Single().Count;

        StartCount(1).Should().Be(1);
        StartCount(4).Should().Be(2);
        StartCount(10).Should().Be(4);
        Enumerable.Range(0, 200).Select(seed => content.Resolve(garrison, 5, ["Obj_Radar"], new SeededRandom(seed))!.Start.Single().Count)
            .Should().OnlyContain(c => c == 2 || c == 3).And.Contain(2).And.Contain(3);
    }

    [Test]
    public void Resolve_LeavesOutSpawnsOfNoCopies()
    {
        var content = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 0, \"max\": 1 }")).Content!;

        var force = content.Resolve(content.Force("haven-garrison")!, 1, ["Obj_Radar"], new SeededRandom(1))!;

        force.Start.Should().BeEmpty();
        force.Reinforcements.Should().HaveCount(2);
    }

    [Test]
    public void Resolve_LeavesOutSpawnsTiedToObjectivesTheContractLacks()
    {
        var content = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }",
            "\"count\": { \"min\": 1, \"max\": 4 }, \"at\": \"nearObjective:Obj_Radar\"")).Content!;

        var force = content.Resolve(content.Force("haven-garrison")!, 3, ["Obj_SAM"], new SeededRandom(1))!;

        force.Start.Should().BeEmpty();
        force.Reinforcements.Should().ContainSingle().Which.When.Kind.Should().Be(ForceTriggerKind.AfterSeconds);
        force.Reinforcements.Single().Spawn.Groups.Should().Equal("Haven_Defense_Constable");
    }

    [Test]
    public void Resolve_KeepsWhichSpawnsAreTargets()
    {
        var content = ForceFixtures.Content();

        var force = content.Resolve(content.Force("haven-garrison")!, 5, ["Obj_Radar"], new SeededRandom(1))!;

        force.Start.Single().Target.Should().BeTrue();
        force.Reinforcements.Should().OnlyContain(r => !r.Spawn.Target);
    }

    [Test]
    public void Resolve_KeepsTheEntry()
    {
        var content = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"order\": \"hunt\"", "\"order\": \"hunt\", \"entry\": \"pod\"")).Content!;

        var force = content.Resolve(content.Force("haven-garrison")!, 5, ["Obj_Radar"], new SeededRandom(1))!;

        force.Reinforcements[0].Spawn.Entry.Should().Be(ForceEntry.Pod);
        force.Start.Single().Entry.Should().Be(ForceEntry.Ground);
    }

    [Test]
    public void HasTargets_WhenAStartSpawnOrReinforcementIsATarget()
    {
        ForceFixtures.Force().HasTargets.Should().BeFalse();
        (ForceFixtures.Force() with { Start = [ForceFixtures.Spawn() with { Target = true }] }).HasTargets.Should().BeTrue();
        var reinforcement = ForceFixtures.Force().Reinforcements[0];
        (ForceFixtures.Force() with { Reinforcements = [reinforcement with { Spawn = reinforcement.Spawn with { Target = true } }] })
            .HasTargets.Should().BeTrue();
    }

    [Test]
    public void Resolve_GivesNoForceWhenNothingIsLeftToSpawn()
    {
        var content = ForceFixtures.Content();
        var radar = new ForcePlacement(ForcePlacementKind.NearObjective, "Obj_Radar");
        var definition = new ForceDefinition("radar-guard", "haven", false,
            [new SpawnDefinition("haven-patrol", new IntRange(1, 1), radar, ForceOrder.Defend, null)],
            [new ReinforcementDefinition(new SpawnDefinition("haven-heavy", new IntRange(1, 1), radar, ForceOrder.Hunt, null),
                new ForceTrigger(ForceTriggerKind.ObjectiveCompleted, Objective: "Obj_Radar"), 1, 0, null)]);

        content.Resolve(definition, 5, ["Obj_SAM"], new SeededRandom(1)).Should().BeNull();
    }

    [Test]
    public void UnfieldedObjectives_AreDestroyObjectivesTheForceFieldsNothingFor()
    {
        var mark = new ContractObjective("mark", "Assassinate the foreman", true, ObjectiveSpec.Destroy("target-squad"));
        var targets = new ContractObjective("sweep", "Destroy the patrol", false, ObjectiveSpec.Destroy());
        var contract = ContractFixtures.Contract() with { Objectives = [mark, targets] };
        var tagged = ForceFixtures.Force() with { Start = [ForceFixtures.Spawn() with { Target = true, Tag = "target-squad" }] };

        contract.UnfieldedObjectives().Should().Equal(mark, targets);
        (contract with { Force = ForceFixtures.Force() }).UnfieldedObjectives().Should().Equal(mark, targets);
        (contract with { Force = tagged }).UnfieldedObjectives().Should().BeEmpty();
    }

    [Test]
    public void UnfieldedObjectives_AreThoseThatNeedMoreUnitsThanTheForceFields()
    {
        ContractObjective Freight(int? need) => new("freight", "Stop the marked haulers", true, ObjectiveSpec.Destroy("marked") with { Need = need });
        var spare = new ContractObjective("plain", "Leave the plain haulers", false, ObjectiveSpec.Spare("plain", 2));
        var column = ForceFixtures.Spawn() with { Count = 1, Groups = ["A", "A", "A"], GroupTags = ["marked", "plain", "marked"] };
        var contract = ContractFixtures.Contract() with { Force = ForceFixtures.Force() with { Start = [column] } };

        (contract with { Objectives = [Freight(null), Freight(2)] }).UnfieldedObjectives().Should().BeEmpty();
        (contract with { Objectives = [Freight(3), spare] }).UnfieldedObjectives().Should().HaveCount(2);
        (contract with { Objectives = [Freight(4), spare], Force = ForceFixtures.Force() with { Start = [column with { Count = 2 }] } })
            .UnfieldedObjectives().Should().BeEmpty();
    }

    [Test]
    public void UnfieldedObjectives_CountTheWavesThatComeWhateverHappensForANumber()
    {
        var freight = new ContractObjective("freight", "Stop the marked haulers", true, ObjectiveSpec.Destroy("marked") with { Need = 2 });
        var all = freight with { Spec = ObjectiveSpec.Destroy("marked") };
        var wave = ForceFixtures.Force().Reinforcements[0] with { Spawn = ForceFixtures.Spawn() with { Count = 2, Tag = "marked" } };

        bool Fields(ContractObjective objective, ForceTriggerKind kind, double value = 2) => !(ContractFixtures.Contract() with
        {
            Objectives = [objective],
            Force = ForceFixtures.Force() with { Start = [], Reinforcements = [wave with { When = new ForceTrigger(kind, value) }] }
        }).UnfieldedObjectives().Any();

        Fields(freight, ForceTriggerKind.AfterSeconds).Should().BeTrue();
        Fields(freight, ForceTriggerKind.EverySeconds).Should().BeTrue();
        Fields(freight, ForceTriggerKind.EnemiesAtMost).Should().BeFalse();
        Fields(freight, ForceTriggerKind.ObjectiveGroup).Should().BeFalse();
        Fields(freight with { Stage = 2 }, ForceTriggerKind.ObjectiveGroup).Should().BeTrue();
        Fields(all, ForceTriggerKind.EnemiesAtMost).Should().BeTrue();
    }

    [Test]
    public void MostCounted_CountsEveryUnitAndFiringUpToTheCap()
    {
        var wave = ForceFixtures.Force().Reinforcements[0] with { Spawn = ForceFixtures.Spawn() with { Count = 1, GroupTags = ["marked"] }, Times = 3 };
        var force = ForceFixtures.Force() with { Start = [ForceFixtures.Spawn() with { Count = 2, Tag = "marked" }], Reinforcements = [wave] };

        force.MostCounted("marked", _ => 4, 30).Should().Be(11);
        force.MostCounted("marked", _ => 4, 10).Should().Be(10);
        (force with { Reinforcements = [wave with { Times = null }] }).MostCounted("marked", _ => 4, 30).Should().Be(30);
        force.MostCounted("plain", _ => 4, 30).Should().Be(0);
    }

    [Test]
    public void MarksEach_ForATagAnObjectiveNeedsANumberOfOrReveals()
    {
        ContractObjective Objective(string id, ObjectiveSpec spec) => new(id, id, false, spec);
        var contract = ContractFixtures.Contract() with
        {
            Objectives =
            [
                Objective("some", ObjectiveSpec.Destroy("marked") with { Need = 2 }), Objective("all", ObjectiveSpec.Destroy("marked")),
                Objective("seen", ObjectiveSpec.Destroy("crates") with { Reveal = new MarkReveal(1, 90) }), Objective("squad", ObjectiveSpec.Destroy("squad"))
            ]
        };

        new[] { "marked", "crates", "squad" }.Select(contract.MarksEach).Should().Equal(true, true, false);
    }

    [Test]
    public void GroupTagsAndColumns_AreKeptWithTheContract()
    {
        var spawn = ForceFixtures.Spawn() with { GroupTags = ["marked", null], Column = "rear", OnContact = new ContactReaction(1.5, 5, 0.5) };

        var read = JsonConvert.DeserializeObject<ForceSpawn>(JsonConvert.SerializeObject(spawn))!;

        read.GroupTags.Should().Equal("marked", null);
        read.Column.Should().Be("rear");
        read.OnContact.Should().Be(new ContactReaction(1.5, 5, 0.5));
        read.Counts("marked").Should().BeTrue();
        read.Counts("plain").Should().BeFalse();
    }

    [Test]
    public void UnfieldedObjectives_AreProtectObjectivesUntilClearedWithoutAFiniteForce()
    {
        var hold = new ContractObjective("hold", "Hold the depots", true, ObjectiveSpec.Protecting(new ProtectTerms(2, UntilCleared: true)));
        var contract = ContractFixtures.Contract() with { Objectives = [hold] };

        contract.UnfieldedObjectives().Should().Equal(hold);
        (contract with { Force = ForceFixtures.Force(times: null) }).UnfieldedObjectives().Should().Equal(hold);
        (contract with { Force = ForceFixtures.Force() }).UnfieldedObjectives().Should().BeEmpty();
    }
}