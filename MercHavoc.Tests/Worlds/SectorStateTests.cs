using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Factions;

namespace MercHavoc.Tests.Worlds;

public class SectorStateTests
{
    [Test]
    public void Founding_IsTheContentsHoldersAndContests()
    {
        var world = WorldFixtures.World();

        world.Founding["open-dunes"].Should().Be(new SectorState(world.Sector("open-dunes")!, world.HolderOf("militia")!, new SectorContest(world.HolderOf("haven")!, 5)));
        world.Founding["fortress-pass"].Should().Be(new SectorState(world.Sector("fortress-pass")!, world.HolderOf("haven")!, null));
    }

    [Test]
    public void Tally_CountsTheUnchallengedSectorsOfEachHolderAndTheContestedOnes()
    {
        var world = WorldFixtures.World();
        var states = new Dictionary<string, SectorState>(world.Founding) { ["fortress-pass"] = new(world.Sector("fortress-pass")!, world.HolderOf("militia")!, null) };

        var tally = SectorTally.Of(world, states);

        tally.Held.Select(h => (h.Holder.Id, h.Sectors)).Should().Equal(("militia", 2), ("hive", 1));
        tally.Contested.Should().Be(1);
    }

    [Test]
    public void Holders_HaveTheLookOfTheirFactions()
    {
        var militia = WorldFixtures.World().HolderOf("militia")!;

        (militia.Colour, militia.Stripe).Should().Be(("#000070", "#0000C0"));
        (militia.Emblem[0, 0], militia.Emblem[1, 0]).Should().Be((true, false));
    }

    [TestCase("#000070", "blue", "colour must be #RRGGBB, not 'blue'")]
    [TestCase("\"#.........#\"]", "\"#\"]", "emblem must be 11 rows")]
    [TestCase("\"stripe\": \"#0000C0\", ", "", "needs a colour, a stripe and an emblem")]
    public void AFactionThatHoldsSectors_NeedsItsLook(string from, string to, string problem)
    {
        var look = WorldFixtures.Look("#000070", "#0000C0");
        look.Should().Contain(from);

        var file = FactionFile.Parse([("militia.json", $$"""{ "schemaVersion": 1, "id": "militia", "name": "Militia", "holds": "militia", {{look.Replace(from, to)}} }""")]);

        file.Errors.Should().ContainSingle().Which.Should().Contain(problem);
    }
}
