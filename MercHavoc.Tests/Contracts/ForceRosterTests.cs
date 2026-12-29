using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ForceRosterTests
{
    [Test]
    public void Start_FieldsEveryCopyOfTheStartSpawns()
    {
        var force = ForceFixtures.Force() with { Start = [ForceFixtures.Spawn(), ForceFixtures.Spawn() with { Count = 1 }] };
        var roster = new ForceRoster(force);

        var copies = roster.Start();

        copies.Should().HaveCount(3);
        copies.Select(c => c.Id).Should().OnlyHaveUniqueItems();
        copies.Should().OnlyContain(c => c.Life == 0);
        roster.Alive.Should().BeEquivalentTo(copies);
    }

    [Test]
    public void Field_AddsCopiesOfASpawn()
    {
        var roster = new ForceRoster(ForceFixtures.Force());
        var start = roster.Start();

        var fielded = roster.Field(ForceFixtures.Spawn() with { Squad = "haven-heavy", Count = 1 });

        fielded.Should().ContainSingle().Which.Spawn.Squad.Should().Be("haven-heavy");
        start.Select(c => c.Id).Should().NotContain(fielded.Single().Id);
        roster.Alive.Should().HaveCount(3);
    }

    [Test]
    public void Destroyed_WithoutRespawn_RetiresTheCopy()
    {
        var roster = new ForceRoster(ForceFixtures.Force());
        var copy = roster.Start()[0];

        roster.Destroyed(copy.Id, 10);

        roster.Alive.Should().NotContain(copy);
        Due(roster, 1000).Should().BeEmpty();
        roster.Armed.Should().BeFalse();
    }

    [Test]
    public void Destroyed_RespawnsTheCopyAfterTheDelay_AsManyTimesAsItRespawns()
    {
        var roster = new ForceRoster(ForceFixtures.Force(respawn: new ForceRespawn(2, 30)) with { Reinforcements = [] });
        var copy = roster.Start()[0];

        roster.Destroyed(copy.Id, 10);
        roster.Pending.Should().ContainSingle().Which.At.Should().Be(40);
        Due(roster, 39).Should().BeEmpty();
        Due(roster, 40).Should().ContainSingle().Which.Should().Be(copy with { Life = 1 });
        Due(roster, 41).Should().BeEmpty();

        roster.Destroyed(copy.Id, 50);
        Due(roster, 80).Single().Life.Should().Be(2);
        roster.Armed.Should().BeTrue("the other copy can still respawn");

        roster.Destroyed(copy.Id, 90);
        Due(roster, 1000).Should().BeEmpty();
        roster.Destroyed(roster.Alive.Single().Id, 100);
        Due(roster, 1000).Should().ContainSingle();
    }

    [Test]
    public void Armed_WhileACopyCanStillRespawn()
    {
        var bounded = new ForceRoster(ForceFixtures.Force(respawn: new ForceRespawn(1, 0)) with { Start = [ForceFixtures.Spawn(new ForceRespawn(1, 0)) with { Count = 1 }] });
        var copy = bounded.Start().Single();
        bounded.Armed.Should().BeTrue();
        bounded.Destroyed(copy.Id, 0);
        bounded.Armed.Should().BeTrue("its respawn is pending");
        Due(bounded, 0);
        bounded.Armed.Should().BeFalse("its last life is in the field");

        var endless = new ForceRoster(ForceFixtures.Force(respawn: new ForceRespawn(null, 5)));
        var first = endless.Start()[0];
        for (var i = 0; i < 10; i++)
        {
            endless.Destroyed(first.Id, i * 10);
            Due(endless, i * 10 + 5).Should().ContainSingle();
        }

        endless.Armed.Should().BeTrue();
    }

    [Test]
    public void Withdraw_TakesTheCopyOutOfTheFieldWithoutRespawning()
    {
        var roster = new ForceRoster(ForceFixtures.Force(respawn: new ForceRespawn(null, 30)));
        var copy = roster.Start()[0];

        roster.Withdraw(copy.Id);
        roster.Destroyed(copy.Id, 0);

        roster.Alive.Should().NotContain(c => c.Id == copy.Id);
        roster.Pending.Should().BeEmpty();
        Due(roster, 1000).Should().BeEmpty();
    }

    [Test]
    public void Destroyed_IgnoresACopyThatIsNotInTheField()
    {
        var roster = new ForceRoster(ForceFixtures.Force(respawn: new ForceRespawn(1, 30)));
        var copy = roster.Start()[0];
        roster.Destroyed(copy.Id, 0);

        roster.Destroyed(copy.Id, 5);
        roster.Destroyed(999, 5);

        roster.Pending.Should().ContainSingle().Which.At.Should().Be(30);
    }

    [Test]
    public void Due_HoldsARespawnWithoutRoom_AndSpawnsItOnceRoomFrees()
    {
        var roster = new ForceRoster(ForceFixtures.Force(respawn: new ForceRespawn(null, 5)) with { Reinforcements = [] });
        var copy = roster.Start()[0];
        roster.Destroyed(copy.Id, 10);

        roster.Due(15, 9, new LivingCap(10), _ => 2, out var held).Should().BeEmpty();
        held.Should().ContainSingle();
        roster.Held.Should().ContainSingle();
        roster.Armed.Should().BeTrue();

        roster.Due(16, 9, new LivingCap(10), _ => 2, out held).Should().BeEmpty();
        held.Should().BeEmpty("it was held already");
        roster.Due(17, 8, new LivingCap(10), _ => 2, out _, allies: 1).Should().BeEmpty("allies take up room too");
        roster.Due(18, 8, new LivingCap(10), _ => 2, out _).Should().ContainSingle();
        roster.Held.Should().BeEmpty();
    }

    // The respawns due at the time with no cap in the way.
    private static IReadOnlyList<ForceCopy> Due(ForceRoster roster, double time) => roster.Due(time, 0, new LivingCap(int.MaxValue), _ => 0, out _);
}
