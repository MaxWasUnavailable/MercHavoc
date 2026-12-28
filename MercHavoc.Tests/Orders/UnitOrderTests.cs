using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Orders;

namespace MercHavoc.Tests.Orders;

public class UnitOrderTests
{
    private static readonly Mark Target = new() { Position = new Vector2(40f, 10f) };

    private static readonly UnitOrder[] Orders =
    [
        UnitOrder.Follow, UnitOrder.Engage, UnitOrder.Hold,
        UnitOrder.TakePosition(new Vector2(5f, 6f), Vector2.UnitX, PositionShape.Wedge),
        UnitOrder.Flank(Target), UnitOrder.FocusFire(Target), UnitOrder.Guard(Target)
    ];

    [Test]
    public void EveryKindHasAnOrder()
    {
        Orders.Select(order => order.Kind).Should().Equal(Enum.GetValues<OrderKind>());
    }

    [Test]
    public void Drive_IsWhatTheOrderComesDownTo()
    {
        Orders.Select(order => order.Drive).Should().Equal(AiOrder.Follow, AiOrder.Engage, AiOrder.Hold, AiOrder.Hold, AiOrder.Engage, AiOrder.Engage, AiOrder.Follow);
    }

    [Test]
    public void TakePosition_CarriesItsPointItsFacingAndItsShape()
    {
        var order = UnitOrder.TakePosition(new Vector2(5f, 6f), new Vector2(0f, 3f), PositionShape.Column);

        order.Point.Should().Be(new Vector2(5f, 6f));
        order.Facing.Should().Be(Vector2.UnitY);
        order.Shape.Should().Be(PositionShape.Column);
        order.Target.Should().BeNull();
    }

    [Test]
    public void TakePosition_NeedsAWayToFace()
    {
        var order = () => UnitOrder.TakePosition(Vector2.Zero, Vector2.Zero, PositionShape.Arc);

        order.Should().Throw<ArgumentException>();
    }

    [Test]
    public void AnOrderStands_AsLongAsItsTarget()
    {
        var target = new Mark();
        var order = UnitOrder.FocusFire(target);
        order.Stands.Should().BeTrue();

        target.Exists = false;

        order.Stands.Should().BeFalse();
        UnitOrder.Engage.Stands.Should().BeTrue();
    }

    private sealed class Mark : IOrderTarget
    {
        public bool Exists { get; set; } = true;
        public Vector2 Position { get; init; }
    }
}
