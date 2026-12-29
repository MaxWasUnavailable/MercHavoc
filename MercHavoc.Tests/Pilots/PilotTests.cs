using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Tests.Pilots;

public class PilotTests
{
    private static readonly PilotRules Rules = PilotFixtures.Book.Rules;

    private static Pilot Pilot(PilotSkills? skills = null, int skillPoints = 0) =>
        new(1, new PilotProfile("Ines", "Okafor", 5, "gets-out", skills ?? PilotFixtures.Founding), CalendarDate.First, skillPoints: skillPoints);

    [Test]
    public void Points_AreTheSumOfTheSkillsLessTwo()
    {
        PilotSkills.Lowest.Points.Should().Be(1);
        PilotFixtures.Founding.Points.Should().Be(3);
        new PilotSkills(4, 4, 4).Points.Should().Be(PilotSkills.MaxPoints).And.Be(10);
        FluentActions.Invoking(() => new PilotSkills(5, 1, 1)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Test]
    public void ASkillPoint_TakesAsManyCompletedContractsAsThePilotHasPoints()
    {
        var pilot = Pilot();

        pilot.RecordContract(true, Rules).Should().BeFalse();
        pilot.RecordContract(false, Rules).Should().BeFalse("a failed contract is no step");
        pilot.RecordContract(true, Rules).Should().BeFalse();
        pilot.RecordContract(true, Rules).Should().BeTrue();

        pilot.Should().BeEquivalentTo(new { Contracts = 4, Progress = 0, SkillPoints = 1 });
        Enumerable.Range(0, 4).Select(_ => pilot.RecordContract(true, Rules)).Should().Equal([false, false, false, true], "a point not spent counts as one the pilot has");
    }

    [Test]
    public void SkillPoints_StopOnceTheyFillEverySkill()
    {
        var pilot = Pilot(new PilotSkills(4, 4, 3), 1);

        Enumerable.Range(0, 20).Any(_ => pilot.RecordContract(true, Rules)).Should().BeFalse();
        pilot.Contracts.Should().Be(20);
    }

    [Test]
    public void Improve_SpendsASkillPointOnOneSkill()
    {
        var pilot = Pilot(new PilotSkills(4, 1, 1), 1);

        pilot.Improve(PilotSkill.Gunnery).Should().Be(ImproveRefusal.HighestLevel);
        pilot.Improve(PilotSkill.Tactics).Should().Be(ImproveRefusal.None);

        pilot.Skills.Should().Be(new PilotSkills(4, 1, 2));
        pilot.Improve(PilotSkill.Tactics).Should().Be(ImproveRefusal.NoSkillPoint);
    }

    [Test]
    public void Rename_ChangesOnlyTheCallsign_AndAnEmptyOneBringsTheDefaultBack()
    {
        var company = PilotFixtures.Outfit(pilots: PilotFixtures.Founding);
        var pilot = company.Pilots.Pilots.Single();
        var (name, callsign) = (pilot.Name, pilot.Callsign);
        callsign.Should().Be(pilot.Profile.Family);

        company.RenamePilot(1, "  <Rust>   Bucket and all the rest ").Callsign.Should().Be("Rust Bucket and all");
        pilot.Name.Should().Be(name);
        pilot.NameWithCallsign.Should().Be($"{pilot.Profile.Given} \"Rust Bucket and all\" {pilot.Profile.Family}");
        PilotFixtures.Reloaded(company).Pilots.Get(1).Callsign.Should().Be("Rust Bucket and all");

        company.RenamePilot(1, " ").Callsign.Should().Be(callsign);
        pilot.NameWithCallsign.Should().Be(name);
    }

    [TestCase("gone")]
    [TestCase("")]
    public void AHabitContentDoesNotHave_StaysWithThePilotThroughASave_AndHasNoEffect(string id)
    {
        var company = PilotFixtures.Outfit();
        var other = PilotFixtures.Book with { Habits = new HabitBook([PilotFixtures.Book.Habits.Find("gets-out")! with { Id = id }]) };
        company.AddPilot(PilotFixtures.Founding, other);

        var habit = PilotFixtures.Reloaded(company).Pilots.Pilots.Single().Profile.Habit;

        habit.Should().Be(id);
        PilotFixtures.Book.Habits.Find(habit).Should().BeNull();
        Rules.KilledChance(true, PilotFixtures.Book.Habits.Find(habit)).Should().Be(Rules.KilledInCompleted);
    }

    [Test]
    public void AnAddedPilot_CanBeGrantedSkillPoints_AndLost()
    {
        var company = PilotFixtures.Outfit();
        var pilot = company.AddPilot(new PilotSkills(4, 4, 3), PilotFixtures.Book);
        company.AddPilot(PilotSkills.Lowest, PilotFixtures.Book).Name.Should().NotBe(pilot.Name);

        company.GrantSkillPoint(pilot.Id).Should().BeTrue();
        company.GrantSkillPoint(pilot.Id).Should().BeFalse("the skills have room for one more");
        company.LosePilot(pilot.Id, "#1 Creaker");

        company.Pilots.Pilots.Should().ContainSingle().Which.Id.Should().Be(2);
        company.Pilots.Lost.Should().ContainSingle().Which.Should().Be(new LostPilot(pilot, company.Date, "#1 Creaker"));
    }

    [Test]
    public void KilledChance_IsHigherInAFailedContract_AndLowerForAPilotWhoGetsOut()
    {
        var habits = PilotFixtures.Book.Habits;

        Rules.KilledChance(true, habits.Find("follows-fire")).Should().Be(0.2);
        Rules.KilledChance(false, null).Should().Be(0.4);
        Rules.KilledChance(false, habits.Find("gets-out")).Should().Be(0.2);
    }
}
