using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EscortColumnTests
{
    private static readonly IReadOnlyList<Vector2> Road = [new(0, 0), new(300, 0), new(600, 0)];
    private static readonly ColumnMeeting Quiet = new(false, false, false);

    private static EscortColumn Column(params float[] xs) => new(Road, xs.Select(x => new Vector2(x, 0)).ToList(), xs.Select(_ => 25f).ToList());

    private static IReadOnlyList<ColumnDrive?> Update(EscortColumn column, float now, float[] xs, float? player, bool coming = true, bool hit = false) =>
        column.Update(now, xs.Select(x => (Vector2?)new Vector2(x, 0)).ToList(), xs.Select((_, i) => i == 0 && hit ? new ColumnMeeting(false, true, false) : Quiet).ToList(),
            player is { } p ? new Vector2(p, 0) : null, coming);

    [Test]
    public void Update_DrivesWhileThePlayersUnitIsNearOneOfThem_AndHoldsOtherwise()
    {
        var column = Column(60, 40, 20);

        Update(column, 0, [60, 40, 20], player: -35).Select(d => d!.Value.Throttle).Should().Equal(1f, 1f, 1f);
        Update(column, 1, [60, 40, 20], player: -45).Select(d => d!.Value.Throttle).Should().OnlyContain(t => t == 0f, "the player's unit is 65 from the tail");
        Update(column, 2, [60, 40, 20], player: 0, coming: false).Select(d => d!.Value.Throttle).Should().OnlyContain(t => t == 0f, "they are told to wait");
        Update(column, 3, [60, 40, 20], player: null).Select(d => d!.Value.Throttle).Should().OnlyContain(t => t == 0f);
    }

    [Test]
    public void Update_TheHeadWaitsForTheTail()
    {
        var column = Column(100, 80, 40);

        Update(column, 0, [100, 80, 40], player: 70).Select(d => d!.Value.Throttle).Should().Equal(1f, 0f, 1f);
        Update(column, 1, [100, 80, 46], player: 70)[1]!.Value.Throttle.Should().Be(1f);
    }

    [Test]
    public void Update_DrivesTowardTheNextRoutePoint_AndIsHomeNearTheEnd()
    {
        var column = Column(310, 590);

        var drives = Update(column, 0, [310, 570], player: 400);

        drives[0]!.Value.Destination.Should().Be(new Vector2(600, 0));
        drives[1]!.Value.Should().Be(new ColumnDrive(new Vector2(600, 0), 0f, false, true));
        column.End.Should().Be(new Vector2(600, 0));
    }

    [Test]
    public void Update_DrivesFasterFromContactOn()
    {
        var column = Column(60);

        Update(column, 0, [60], player: 40);
        column.Speed.Should().Be(EscortColumn.Cruise);
        Update(column, 1, [60], player: 40, hit: true);
        Update(column, 2, [60], player: 40);

        column.Speed.Should().Be(EscortColumn.Cruise * 1.5f);
    }

    [Test]
    public void Update_KeepsAStuckUnitToBeMoved_WhileTheGateIsShut()
    {
        var column = Column(60);
        for (var t = 0; t <= 10; t++)
            Update(column, t, [60], player: 40)[0]!.Value.Rescue.Should().BeFalse("the player's unit is near it");

        column.Stalled(0).Should().BeTrue();
        var away = Update(column, 11, [60], player: -30)[0]!.Value;

        away.Throttle.Should().Be(0f, "the player's unit is too far for the column to drive");
        away.Rescue.Should().BeTrue();
        column.Rescued(0, new Vector2(80, 0));
        column.Stalled(0).Should().BeFalse();
    }

    [Test]
    public void Update_DrivesOnlyWithThePlayersUnitNearOneThatIsntStuck()
    {
        var column = Column(100, 80, 60);
        for (var t = 0; t <= 10; t++)
            Update(column, t, [100 + 7 * t, 80 + 7 * t, 60], player: 40);
        column.Stalled(2).Should().BeTrue();

        Update(column, 11, [170, 150, 60], player: 40).Take(2).Select(d => d!.Value.Throttle).Should().OnlyContain(t => t == 0f,
            "the player's unit stays by the stuck one");
        Update(column, 12, [170, 150, 60], player: 130).Take(2).Select(d => d!.Value.Throttle).Should().Equal(1f, 1f);
    }

    // Three trucks at 7 units a second on a straight road, the middle one never past 150 until it is moved 20 along. The
    // player's unit keeps beside the one nearest the end.
    [Test]
    public void AColumn_WithOneStuck_BringsEveryOneHome()
    {
        float[] xs = [40, 20, 0];
        var column = Column(xs);
        var player = 30f;
        var home = new bool[xs.Length];
        var moved = 0;

        for (var step = 0; step < 3000 && !home.All(h => h); step++)
        {
            var now = step * 0.1f;
            var drives = column.Update(now, xs.Select((x, i) => home[i] ? (Vector2?)null : new Vector2(x, 0)).ToList(), xs.Select(_ => Quiet).ToList(),
                new Vector2(player, 0), true);
            for (var i = 0; i < xs.Length; i++)
            {
                if (drives[i] is not { } drive || home[i])
                    continue;
                home[i] = drive.Home;
                if (drive.Rescue)
                {
                    xs[i] += 20f;
                    moved++;
                    column.Rescued(i, new Vector2(xs[i], 0));
                    continue;
                }

                var next = xs[i] + drive.Throttle * column.Speed * 0.1f;
                xs[i] = i == 1 && moved == 0 ? Math.Min(next, 150f) : next;
            }

            var lead = xs.Where((_, i) => !home[i]).DefaultIfEmpty(600).Max();
            player = Math.Min(player + 8f * 0.1f, lead);
        }

        home.Should().OnlyContain(h => h);
        moved.Should().Be(1);
    }

    [Test]
    public void Route_IsTheLongestPathFromItsEndNearer()
    {
        IReadOnlyList<IReadOnlyList<Vector2>> paths = [[new(0, 0), new(50, 0)], [new(0, 100), new(400, 100), new(400, 400)], [new(9, 9)]];

        EscortColumn.Route(paths, new Vector2(390, 380)).Should().Equal(new Vector2(400, 400), new Vector2(400, 100), new Vector2(0, 100));
        EscortColumn.Route(paths, new Vector2(10, 90)).Should().Equal(new Vector2(0, 100), new Vector2(400, 100), new Vector2(400, 400));
        EscortColumn.Route([[new(9, 9)]], Vector2.Zero).Should().BeEmpty();
    }

    [Test]
    public void Ends_DropAtTheEndNearestADrop_AndExtractAtTheOther()
    {
        IReadOnlyList<IReadOnlyList<Vector2>> paths = [[new(0, 100), new(400, 100), new(400, 400)]];

        EscortColumn.Ends(paths, [new(30, 300), new(380, 420), new(10, 120)], [new(0, 80), new(420, 390)])
            .Should().Be((2, 1));
        EscortColumn.Ends(paths, [new(380, 420)], [new(0, 80), new(420, 390)]).Should().Be((0, 0));
        EscortColumn.Ends([], [new(0, 0)], [new(1, 1)]).Should().BeNull();
    }
}
