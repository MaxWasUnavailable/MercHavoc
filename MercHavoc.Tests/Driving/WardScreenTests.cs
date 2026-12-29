using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class WardScreenTests
{
    private const float Radius = 14f;
    private const float Spacing = 12f;

    private static readonly Vector2 Pace = new(7, 0);

    private static readonly (int, Vector2)[] Three = [(1, new Vector2(-10, 5)), (2, new Vector2(-10, 0)), (3, new Vector2(-10, -5))];

    // A ward that drives with no vehicle behind it.
    private static readonly WardConvoy Alone = new([Vector2.Zero], Vector2.UnitX, Pace);

    private WardScreen _screen = null!;

    [SetUp]
    public void SetUp() => _screen = new WardScreen();

    [Test]
    public void MembersStandBetweenTheWardAndWhatTheyFace()
    {
        Lay(0f, Vector2.Zero);

        var places = Places(Vector2.Zero);
        places.Should().OnlyContain(place => Math.Abs(place.Length() - Radius) < 0.1f && place.X > 0f);
        places.Average(place => place.Y).Should().BeApproximately(0f, 0.1f);
    }

    [Test]
    public void ThePlacesMoveAlongWithTheWard()
    {
        Lay(0f, Vector2.Zero);
        var before = Places(Vector2.Zero);
        var ward = new Vector2(30, 4);

        Lay(1f, ward);

        Places(ward).Should().Equal(before.Select(place => place + ward));
    }

    [TestCase(10f, 8f, true)]
    [TestCase(28f, 15f, true)]
    [TestCase(10f, 10f, false)]
    [TestCase(20f, 40f, false)]
    public void TheWayOfTheWardIsItsLegsAndTheRoomRoundThem(float x, float y, bool onIt)
    {
        Vector2[] way = [Vector2.Zero, new(20, 0), new(20, 30)];

        WardScreen.IsOnWay(new Vector2(x, y), way, 9f).Should().Be(onIt);
    }

    [Test]
    public void MembersKeepOffTheWayOfTheWard()
    {
        Vector2[] way = [Vector2.Zero, new(20, 0), new(20, 30)];

        Lay(0f, Vector2.Zero, point => !WardScreen.IsOnWay(point, way, 9f));

        _screen.Files.Should().BeFalse();
        Places(Vector2.Zero).Should().OnlyContain(place => !WardScreen.IsOnWay(place, way, 9f));
    }

    [Test]
    public void MembersFileBehindTheWardInANarrowWay_AndComeOutOfItWhereThereIsRoom()
    {
        Lay(0f, Vector2.Zero, _ => false, InStreet);

        _screen.Files.Should().BeTrue();
        Places(Vector2.Zero).Should().OnlyContain(place => place.X < 0f && InStreet(place)).And.OnlyHaveUniqueItems();

        Lay(1f, Vector2.Zero);
        _screen.Files.Should().BeTrue();
        Lay(WardScreen.Retry, Vector2.Zero);
        _screen.Files.Should().BeFalse();
        Places(Vector2.Zero).Should().OnlyContain(place => place.X > 0f);
    }

    [Test]
    public void MembersThatStillFileWhenTheyLookAgain_AreGivenTheFilePlacesAfresh()
    {
        (int, Vector2)[] queue = [(1, new Vector2(-20, 0)), (2, new Vector2(-30, 0)), (3, new Vector2(-40, 0))];
        Lay(0f, Vector2.Zero, LeftOnly, members: queue);
        var places = Places(Vector2.Zero);

        Lay(WardScreen.Retry, Vector2.Zero, LeftOnly, members: [(1, queue[2].Item2), (2, queue[1].Item2), (3, queue[0].Item2)]);

        Places(Vector2.Zero).Should().Equal(places[2], places[1], places[0]);
    }

    [Test]
    public void AFilePlaceThatStopsBeingUsable_IsLaidAfresh()
    {
        Lay(0f, Vector2.Zero, _ => false);
        var taken = Places(Vector2.Zero)[1];

        Lay(1f, Vector2.Zero, _ => false, point => Vector2.Distance(point, taken) > 3f);

        Places(Vector2.Zero).Should().OnlyContain(place => Vector2.Distance(place, taken) > 3f);
    }

    [Test]
    public void ByADrivingWard_OnlyMembersWithoutAPlaceBesideItFile()
    {
        Lay(0f, Vector2.Zero, LeftOnly, convoy: Alone);

        var places = Places(Vector2.Zero);
        places.Count(LeftOnly).Should().Be(1);
        places.Count(place => place.X <= -Radius + 0.1f && Math.Abs(place.Y) < 0.1f).Should().Be(2);

        Lay(1f, Vector2.Zero, LeftOnly, convoy: Alone);
        Places(Vector2.Zero).Should().Equal(places);

        Lay(WardScreen.Retry, Vector2.Zero, convoy: Alone);
        _screen.Files.Should().BeFalse();
    }

    [Test]
    public void ByAStandingWard_AllFileWhenOneHasNoPlaceBesideIt()
    {
        Lay(0f, Vector2.Zero, LeftOnly);

        Places(Vector2.Zero).Should().OnlyContain(place => place.X < 0f && Math.Abs(place.Y) < 0.1f);
    }

    [Test]
    public void TheFileStartsBehindTheLastVehicleOfTheColumn()
    {
        var tail = new Vector2(30, 20);

        Lay(0f, Vector2.Zero, _ => false, convoy: new WardConvoy([Vector2.Zero, tail], Vector2.UnitY, Pace));

        Places(Vector2.Zero).Should().OnlyContain(place => Math.Abs(place.X - tail.X) < 0.1f && place.Y <= tail.Y - Radius + 0.1f);
    }

    // Members 10 behind the ward and 5, 0 and -5 beside its way, with the last vehicle of the column 40 behind the ward.
    [Test]
    public void AMemberThatFilesAheadOfTheLastVehicle_LetsTheColumnPassBesideItsWay()
    {
        const float room = 4f;
        Vector2[] column = [Vector2.Zero, new(-20, 0), new(-40, 0)];

        Lay(0f, Vector2.Zero, _ => false, point => !WardScreen.IsOnWay(point, column, room), new WardConvoy(column, Vector2.UnitX, Pace));

        var places = Places(Vector2.Zero);
        foreach (var i in new[] { 0, 2 })
            KeepPace.Ahead(Three[i].Item2, places[i], Pace).Should().Be(Three[i].Item2);
        places[1].X.Should().Be(Three[1].Item2.X);
        Math.Abs(places[1].Y).Should().BeInRange(room, room + 1.5f);
    }

    // The only place is left of the column, and the member is right of it.
    [Test]
    public void AMemberDoesntCrossTheColumnToItsPlace()
    {
        (int, Vector2)[] one = [(1, new Vector2(-10, -12))];
        var convoy = new WardConvoy([Vector2.Zero, new(-20, 0), new(-40, 0)], Vector2.UnitX, Pace);

        Lay(0f, Vector2.Zero, LeftOnly, convoy: convoy, members: one);
        _screen.TryGet(1, Vector2.Zero, out var place).Should().BeTrue();
        KeepPace.Ahead(one[0].Item2, place, Pace).Should().Be(one[0].Item2);

        Lay(WardScreen.Retry, Vector2.Zero, LeftOnly, convoy: convoy, members: [(1, new Vector2(-54, 0))]);
        _screen.Files.Should().BeFalse();
    }

    [Test]
    public void AMemberThatFilesAheadOfTheLastVehicle_DrivesAlongWhereThereIsNoRoomToWait()
    {
        Lay(0f, Vector2.Zero, _ => false, _ => false, new WardConvoy([Vector2.Zero, new(-40, 0)], Vector2.UnitX, Pace));

        Places(Vector2.Zero).Should().Equal(Three.Select(member => member.Item2));
    }

    // What the members face is behind the ward, so that is the way they file away from.
    [Test]
    public void AMemberBehindAWardAlone_DoesntWaitForItToPass_WhenTheyFaceBackwards()
    {
        Lay(0f, Vector2.Zero, _ => false, convoy: Alone with { Heading = -Vector2.UnitX });

        Places(Vector2.Zero).Should().OnlyContain(place => place.X >= Radius - 0.1f);
    }

    [Test]
    public void AMemberSlowerThanTheWardFiles_UntilTheWardIsSlowEnoughForIt()
    {
        const int slow = 2;
        (int, float)[] speeds = [(1, 28f), (slow, 6.1f), (3, 28f)];

        Lay(0f, Vector2.Zero, convoy: Alone, speeds: speeds);
        var places = Places(Vector2.Zero);
        places[slow - 1].X.Should().BeLessThan(-Radius + 0.1f);
        places.Where((_, i) => i != slow - 1).Should().OnlyContain(place => place.X > 0f);

        Lay(0.5f, Vector2.Zero, convoy: Alone with { Velocity = new Vector2(5.5f, 0) }, speeds: speeds);
        Places(Vector2.Zero)[slow - 1].X.Should().BeNegative();

        Lay(1f, Vector2.Zero, convoy: Alone with { Velocity = new Vector2(3, 0) }, speeds: speeds);
        _screen.Files.Should().BeFalse();
    }

    [Test]
    public void TheColumnBehindAWard_IsOneVehicleBehindAnother()
    {
        var ward = new Vector2(100, 0);
        Vector2[] others =
        [
            new(118, 0), // ahead of the ward
            new(100, 12), // beside it
            new(82, 0),
            new(70, -14), // round a corner
            new(70, -80) // too far behind
        ];

        var convoy = WardConvoy.Behind(ward, Vector2.UnitX, others, Pace);
        convoy.Column.Should().Equal(ward, new(82, 0), new(70, -14));
        convoy.Heading.Should().Be(Vector2.Normalize(new(12, 14)));

        var alone = WardConvoy.Behind(ward, Vector2.UnitX, others[..2], Pace);
        alone.Tail.Should().Be(ward);
        alone.Heading.Should().Be(Vector2.UnitX);
    }

    [TestCase(3, 24.2f)]
    [TestCase(4, 19.8f)]
    [TestCase(8, Spacing)]
    public void MembersThatLookAllWaysStandEvenlyRoundTheWard(int count, float spacing)
    {
        WardScreen.AllRound(count, Radius, Spacing).Should().BeApproximately(spacing, 0.1f);
    }

    private static bool InStreet(Vector2 point) => Math.Abs(point.Y) < 4f;

    // Room for one beside the ward.
    private static bool LeftOnly(Vector2 point) => point.Y > Radius - 1f;

    private void Lay(float time, Vector2 ward, Func<Vector2, bool>? beside = null, Func<Vector2, bool>? behind = null, WardConvoy? convoy = null,
        (int Id, float Top)[]? speeds = null, (int, Vector2)[]? members = null) =>
        _screen.Lay(time, ward, Vector2.UnitX, Radius, Spacing,
            (members ?? Three).Select((member, i) => new ScreenMember(member.Item1, member.Item2 + ward, speeds?[i].Top ?? 28f)).ToList(), null,
            beside ?? (_ => true), behind ?? (_ => true), convoy);

    private List<Vector2> Places(Vector2 ward) => Three.Select(member =>
    {
        _screen.TryGet(member.Item1, ward, out var place).Should().BeTrue();
        return place;
    }).ToList();
}
