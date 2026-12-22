using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ContractMapTests
{
    private const double Spacing = 40;

    private static readonly Contract[] Board =
    [
        On("c-0", "SD_DuneDepot"),
        On("c-1", "MC_CityGates"),
        On("c-2", "SD_DuneGateway"),
        On("c-3", "SD_Escort"),
        On("c-4", "OS_Unplaced")
    ];

    private static readonly Dictionary<string, MissionSite> Sites = new()
    {
        ["SD_DuneDepot"] = new MissionSite("M_DuneDepot", new MapPoint(300, 200)),
        ["MC_CityGates"] = new MissionSite("M_Grid", new MapPoint(900, 250)),
        ["SD_DuneGateway"] = new MissionSite("M_DuneGateway", new MapPoint(320, 210)),
        ["SD_Escort"] = new MissionSite("M_DuneGateway", new MapPoint(320, 210))
    };

    [Test]
    public void Contracts_AreTheBoardIndicesOfTheContractsOnTheGivenMissions()
    {
        ContractMap.Contracts(Board, ["SD_DuneGateway", "SD_DuneDepot", "SD_Sabotage"]).Should().Equal(0, 2);
    }

    [TestCase("c-2", "c-2", TestName = "{m}_KeepsTheContractStillListed")]
    [TestCase("c-1", "c-0", TestName = "{m}_OfAContractNoLongerListed_IsTheFirst")]
    [TestCase(null, "c-0", TestName = "{m}_WithoutAChoice_IsTheFirst")]
    public void Selection(string? preferred, string expected) =>
        ContractMap.Selection([Board[0], Board[2]], preferred).Should().Be(expected);

    [Test]
    public void Selection_WithNoContractsListed_IsNone() => ContractMap.Selection([], "c-0").Should().BeNull();

    [Test]
    public void RegionOf_IsTheRegionOfTheListedMissionNearestOnTheMap()
    {
        var listed = new[] { ("Dunes", new MapPoint(300, 200)), ("Grid", new MapPoint(900, 250)), ("Canyons", new MapPoint(285, 450)) };

        ContractMap.RegionOf(new MapPoint(355, 175), listed).Should().Be("Dunes");
        ContractMap.RegionOf(new MapPoint(700, 250), listed).Should().Be("Grid");
        ContractMap.RegionOf(new MapPoint(355, 175), Array.Empty<(string, MapPoint)>()).Should().BeNull();
    }

    [Test]
    public void Pins_HoldTheContractsOfEachMap_InBoardOrder_AndLeaveOutContractsWithoutASite()
    {
        var pins = ContractMap.Pins(Board, Sites, Spacing);

        pins.Select(p => (p.Map, Contracts: string.Join(",", p.Contracts)))
            .Should().Equal(("M_DuneDepot", "0"), ("M_Grid", "1"), ("M_DuneGateway", "2,3"));
    }

    [Test]
    public void Pins_FarApart_StayOnTheirMaps()
    {
        var pins = ContractMap.Pins(Board.Take(2).ToList(), Sites, Spacing);

        pins.Should().OnlyContain(p => p.Position == p.Location);
    }

    [Test]
    public void Pins_OnOnePoint_TakeTheNearestFreePlaces_StartingAbove()
    {
        var sites = new Dictionary<string, MissionSite>
        {
            ["A"] = new("M_A", new MapPoint(500, 500)),
            ["B"] = new("M_B", new MapPoint(500, 500)),
            ["C"] = new("M_C", new MapPoint(500, 500))
        };

        var pins = ContractMap.Pins([On("a", "A"), On("b", "B"), On("c", "C")], sites, Spacing);

        ShouldBeAt(pins[0].Position, 500, 500);
        ShouldBeAt(pins[1].Position, 500, 500 + Spacing);
        // The first place on the ring one spacing out that is a spacing from both: 67.5 degrees on from straight up.
        var angle = Math.PI / 2 + 3 * Math.PI / 8;
        ShouldBeAt(pins[2].Position, 500 + Spacing * Math.Cos(angle), 500 + Spacing * Math.Sin(angle));
    }

    [Test]
    public void Pins_KeepClearOfBlockedAreas_AtTheNearestFreePlace()
    {
        var label = new MapArea(new MapPoint(240, 170), new MapPoint(360, 230));

        var pins = ContractMap.Pins(Board.Take(1).ToList(), Sites, Spacing, [label]);

        ShouldBeAt(pins[0].Position, 300, 200 + 1.5 * Spacing);
    }

    [Test]
    public void Pins_StayOnTheirLocation_BesideABlockedAreaLevelWithIt()
    {
        var label = new MapArea(new MapPoint(330, 180), new MapPoint(430, 220));

        var pins = ContractMap.Pins(Board.Take(1).ToList(), Sites, Spacing, [label]);

        pins[0].Position.Should().Be(pins[0].Location);
    }
    private static Contract On(string id, string mission) => ContractFixtures.Contract() with { Id = id, Mission = mission };

    private static void ShouldBeAt(MapPoint point, double x, double y)
    {
        point.X.Should().BeApproximately(x, 1e-6);
        point.Y.Should().BeApproximately(y, 1e-6);
    }
}
