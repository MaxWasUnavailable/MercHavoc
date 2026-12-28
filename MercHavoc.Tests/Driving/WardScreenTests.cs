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

    private static readonly (int, Vector2)[] Three = [(1, new Vector2(-10, 5)), (2, new Vector2(-10, 0)), (3, new Vector2(-10, -5))];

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

    [TestCase(3, 24.2f)]
    [TestCase(4, 19.8f)]
    [TestCase(8, Spacing)]
    public void MembersThatLookAllWaysStandEvenlyRoundTheWard(int count, float spacing)
    {
        WardScreen.AllRound(count, Radius, Spacing).Should().BeApproximately(spacing, 0.1f);
    }

    private static bool InStreet(Vector2 point) => Math.Abs(point.Y) < 4f;

    private void Lay(float time, Vector2 ward, Func<Vector2, bool>? beside = null, Func<Vector2, bool>? behind = null) =>
        _screen.Lay(time, ward, Vector2.UnitX, Radius, Spacing, Three.Select(member => (member.Item1, member.Item2 + ward)).ToList(), null,
            beside ?? (_ => true), behind ?? (_ => true));

    private List<Vector2> Places(Vector2 ward) => Three.Select(member =>
    {
        _screen.TryGet(member.Item1, ward, out var place).Should().BeTrue();
        return place;
    }).ToList();
}
