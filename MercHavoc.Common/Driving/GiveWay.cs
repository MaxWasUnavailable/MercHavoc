using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     A vehicle near another: where it is, how it moves, how far its hull reaches from its centre, the room the other keeps
///     from its hull, whether it goes first, so that the other gives way to it, or the other only keeps from driving into
///     it, and whether it stands where it was going.
/// </summary>
public readonly struct Passer(Vector2 position, Vector2 velocity, float reach, float margin = GiveWay.Margin, bool first = true, bool settled = false,
    bool held = false)
{
    /// <summary>Where its centre is.</summary>
    public Vector2 Position { get; } = position;

    /// <summary>Its velocity, in units per second.</summary>
    public Vector2 Velocity { get; } = velocity;

    /// <summary>How far its hull reaches from its centre.</summary>
    public float Reach { get; } = reach;

    /// <summary>The room kept from its hull.</summary>
    public float Margin { get; } = margin;

    /// <summary>True when it goes first: the other gives way to it.</summary>
    public bool First { get; } = first;

    /// <summary>True when it stands where it was going, so a place within its room is as far as another gets.</summary>
    public bool Settled { get; } = settled;

    /// <summary>True when it stands short of where it was going because others hold the place.</summary>
    public bool Held { get; } = held;
}

/// <summary>How a vehicle gives way.</summary>
public enum Yield
{
    /// <summary>It drives as it would.</summary>
    None,

    /// <summary>It brakes, or waits for a vehicle crossing its way.</summary>
    Wait,

    /// <summary>It drives round a vehicle standing in its way.</summary>
    Around,

    /// <summary>It moves off the way of a vehicle driving at it.</summary>
    Aside
}

/// <summary>A vehicle's move after giving way, how it gave way, and whether it is still within its patience.</summary>
public readonly struct GiveWayStep(Vector2 move, Yield yield, bool patient)
{
    /// <summary>The move it makes.</summary>
    public Vector2 Move { get; } = move;

    /// <summary>How it gives way.</summary>
    public Yield Yield { get; } = yield;

    /// <summary>
    ///     True while it has given way for less than <see cref="GiveWay.Patience" /> seconds on end; past that it no longer
    ///     counts as not trying to get anywhere.
    /// </summary>
    public bool Patient { get; } = patient;
}

/// <summary>
///     How a vehicle keeps clear of the vehicles near it and gives way to those that go first, keeping its hull a margin
///     (<see cref="Margin" /> unless the passer has its own) clear of theirs. The room it keeps from one is their two reaches
///     and the margin. When its own motion would take it within the room of one that goes first within
///     <see cref="Lookahead" /> seconds, or within <see cref="Clearance" /> of the hull of one that doesn't, it brakes: it
///     steers against its motion, which the game's tank and wheeled controllers take as reversing. Slower than
///     <see cref="Moving" /> it doesn't brake. It brakes at full
///     where it would come within <see cref="Clearance" /> of the hull, and less the nearer the edge of the room it would
///     pass one that goes first; of several that call for a brake, the hardest counts. It doesn't press on to
///     within <see cref="Clearance" /> of the hull of one that doesn't go first: it keeps only the part of its move that
///     passes it, and drives round it on its right when that one stands straight in its way. Of those that go first: when
///     one drives at it, faster than <see cref="Moving" />, with its way passing the vehicle within that room and the vehicle
///     no further ahead of it than the room and what it closes in <see cref="Lookahead" /> seconds, the vehicle moves off its
///     way, across it to the side it is on, or to its left when it is straight in its way, so that the two pass on their
///     right; and it keeps only the part of its move that passes each one in front of it that is within the room and what
///     the vehicle closes on it in <see cref="BrakeTime" /> seconds: it waits behind one that is moving, unless that one moves
///     on away from it, which it follows, braking as above, and drives round one that
///     stands, on its side of it or on its right when it is straight ahead, turning away from it the further it is within
///     the room, until it drives straight away at the margin from its hull. Deeper than <see cref="Depth" /> within the room
///     of one that stands, it backs away whatever its move, also when it was standing still. Moving off a way is patient for
///     as long as it lasts: it ends when the other has passed.
/// </summary>
public sealed class GiveWay
{
    /// <summary>The room kept between two hulls, unless a passer has its own.</summary>
    public const float Margin = 2f;

    /// <summary>The speed above which a vehicle counts as moving, in units per second.</summary>
    public const float Moving = 1f;

    /// <summary>How far ahead a vehicle looks for one driving at it, in seconds of their closing speed.</summary>
    public const float Lookahead = 1f;

    /// <summary>How long a vehicle takes to stop, in seconds of its closing speed.</summary>
    public const float BrakeTime = 0.5f;

    /// <summary>How long a vehicle gives way on end before it counts as trying to get somewhere again, in seconds.</summary>
    public const float Patience = 5f;

    /// <summary>How deep within the room of a passer that goes first a vehicle goes before it backs away from it.</summary>
    public const float Depth = 0.5f;

    /// <summary>The least gap a vehicle keeps between its hull and that of a passer that doesn't go first.</summary>
    public const float Clearance = 0.5f;

    /// <summary>How long standing vehicles that go first keep one that presses on, in seconds.</summary>
    public const float Standoff = 1f;

    // A part of the move this small after giving way is a wait; so is braking this hard or harder.
    private const float Slight = 0.2f;

    // The cosine of the angle off a way within which a passer within its room blocks it.
    private const float Spread = 0.5f;

    // The least part of its move with which a vehicle backs away from a standing one.
    private const float Nudge = 0.5f;

    private float? _since;
    private float _lastStep;
    private float _kept;

    /// <summary>
    ///     True while a vehicle that presses on, having given way to those standing about it, keeps only <see cref="Clearance" />
    ///     from their hulls.
    /// </summary>
    public bool PassesClose { get; private set; }

    /// <summary>
    ///     True when the vehicle numbered <paramref name="index" /> goes first before the one numbered
    ///     <paramref name="other" />: a member of a squad (<paramref name="member" />, <paramref name="otherMember" />) before
    ///     a vehicle outside one, else the lower number.
    /// </summary>
    public static bool GoesFirst(int index, bool member, int other, bool otherMember) => member != otherMember ? member : index < other;

    /// <summary>
    ///     The move of a vehicle at <paramref name="position" /> moving at <paramref name="velocity" />, whose hull reaches
    ///     <paramref name="reach" /> from its centre and that would make <paramref name="move" />, after giving way to the
    ///     <paramref name="passers" /> at <paramref name="time" />. <paramref name="clear" /> tells whether a way is clear of
    ///     obstacles. A way is blocked by an obstacle, or by another passer within its room less than 60 degrees off it: a
    ///     vehicle moving off a way or round a vehicle takes the other side when its own is blocked, and a vehicle moving off a
    ///     way drives on along it when both are; with no way open round a vehicle it waits, and with none off a way it keeps
    ///     its move and gives way as to any other.
    /// </summary>
    /// <remarks>
    ///     A vehicle that <paramref name="presses" /> on gives way to those standing about it only until they have kept it for
    ///     <see cref="Standoff" /> seconds in all: then it passes them as it does those that don't go first, until none of them
    ///     stands near any more.
    /// </remarks>
    public GiveWayStep Step(float time, Vector2 position, Vector2 velocity, float reach, Vector2 move, IEnumerable<Passer> passers,
        Func<Vector2, bool> clear, bool presses = false)
    {
        var near = passers.ToList();
        PassesClose = WasKept(time, position, velocity, reach, move, near, presses);
        if (PassesClose)
            near = near.Select(passer => Stands(passer) ? new Passer(passer.Position, passer.Velocity, passer.Reach, Clearance, first: false, passer.Settled, passer.Held) : passer).ToList();
        var yield = Yield.None;
        var braking = 0f;
        foreach (var passer in near)
        {
            var hulls = reach + passer.Reach;
            var room = hulls + passer.Margin;
            if (passer.First && OffItsWay(position, velocity, passer, room, Open) is { } aside)
            {
                move = aside;
                yield = Yield.Aside;
                break;
            }

            braking = Math.Max(braking, Braking(position, velocity, passer, hulls));
            if (passer.First && Past(position, velocity, move, passer, room, Open) is { } past)
            {
                move = past.Move;
                yield = past.Yield;
            }
            else if (!passer.First && Pressing(position, move, passer, hulls + Clearance, Open) is { } pass)
            {
                move = pass;
                yield = pass.Length() == 0f ? Yield.Wait : Yield.Around;
            }
        }

        if (braking > 0f && yield != Yield.Aside)
        {
            move = move * (1f - braking) - Vector2.Normalize(velocity) * braking;
            if (braking >= Slight)
                yield = Yield.Wait;
        }

        if (yield == Yield.None)
        {
            _since = null;
            return new GiveWayStep(move, yield, true);
        }

        if (yield == Yield.Aside)
            return new GiveWayStep(move, yield, true);

        _since ??= time;
        return new GiveWayStep(move, yield, time - _since.Value < Patience);

        // A way clear of obstacles that doesn't lead into the room of another of the passers.
        bool Open(Vector2 way) => clear(way) && near.All(other =>
        {
            var to = other.Position - position;
            var distance = to.Length();
            return distance >= reach + other.Reach + other.Margin || Vector2.Dot(way, to) <= distance * Spread;
        });
    }

    /// <summary>True for a passer that goes first and stands.</summary>
    public static bool Stands(Passer passer) => passer.First && passer.Velocity.Length() < Moving;

    // True once vehicles that stand and go first have kept one that presses on from getting anywhere for the standoff: the time it
    // was slow within their room and a margin with somewhere to go.
    private bool WasKept(float time, Vector2 position, Vector2 velocity, float reach, Vector2 move, List<Passer> near, bool presses)
    {
        var passed = Math.Max(time - _lastStep, 0f);
        _lastStep = time;
        if (!presses || !near.Any(passer => Stands(passer) && Vector2.Distance(passer.Position, position) < reach + passer.Reach + passer.Margin + Margin))
            _kept = 0f;
        else if (_kept < Standoff && move != Vector2.Zero && velocity.Length() < Moving)
            _kept += passed;
        return _kept >= Standoff;
    }

    // Across the passer's way to the vehicle's side of it (its left when straight in it), or the other, or along its way,
    // while it drives at the vehicle faster than the vehicle moves on ahead of it; null when it doesn't drive at the vehicle
    // or no way is clear, so that the passer drives round it.
    private static Vector2? OffItsWay(Vector2 position, Vector2 velocity, Passer passer, float room, Func<Vector2, bool> clear)
    {
        var speed = passer.Velocity.Length();
        if (speed < Moving)
            return null;
        var way = passer.Velocity / speed;
        var from = position - passer.Position;
        var ahead = Vector2.Dot(from, way);
        var across = Cross(way, from);
        var closing = Math.Max(0f, Vector2.Dot(passer.Velocity - velocity, way));
        if (closing < Moving || ahead <= 0f || ahead > room + closing * Lookahead || Math.Abs(across) >= room)
            return null;
        var side = Left(way) * (Math.Abs(across) > 0.01f ? Math.Sign(across) : 1f);
        return clear(side) ? side : clear(-side) ? -side : clear(way) ? way : null;
    }

    // How hard the vehicle brakes for the passer, from 0 to 1, while its motion carries it toward the passer, closing on it: at
    // full when that takes it within the clearance of the passer's hull before the lookahead is up, and for one that goes
    // first less the further out in the room it takes it, if its margin is wider than the clearance. Not at a creep, whose
    // direction says little.
    private static float Braking(Vector2 position, Vector2 velocity, Passer passer, float hulls)
    {
        var to = passer.Position - position;
        var closing = velocity - passer.Velocity;
        var toward = Vector2.Dot(to, closing);
        if (velocity.Length() < Moving || Vector2.Dot(velocity, to) <= 0f || toward <= 0f)
            return 0f;
        var nearest = (to - closing * Math.Min(toward / closing.LengthSquared(), Lookahead)).Length() - hulls;
        if (nearest < Clearance)
            return 1f;
        return passer.First && nearest < passer.Margin ? (passer.Margin - nearest) / (passer.Margin - Clearance) : 0f;
    }

    // The part of the move that passes the passer, while the vehicle closes on it within the room; away from a standing
    // one that is deeper than the depth within the room, whatever the move; null otherwise, and for one that moves on away
    // from the vehicle (braking keeps it from closing in).
    private static (Vector2 Move, Yield Yield)? Past(Vector2 position, Vector2 velocity, Vector2 move, Passer passer, float room,
        Func<Vector2, bool> clear)
    {
        var length = move.Length();
        var to = passer.Position - position;
        var distance = to.Length();
        if (distance == 0f)
            return null;
        var toward = to / distance;
        var standing = passer.Velocity.Length() < Moving;
        var into = length == 0f ? 0f : Vector2.Dot(move, toward);
        var closing = Math.Max(0f, Vector2.Dot(velocity - passer.Velocity, toward));
        if (into <= 0f)
            return standing && distance < room - Depth && -into < Nudge && clear(-toward)
                ? (move - toward * (into + Nudge), Yield.Around)
                : null;
        if (distance >= room + closing * BrakeTime)
            return null;
        if (Vector2.Dot(passer.Velocity, toward) >= Moving)
            return null;

        var past = move - toward * into;
        if (!standing)
            return past.Length() < Slight * length ? (Vector2.Zero, Yield.Wait) : (past, Yield.Around);
        // Round a standing one, on the right when it is straight ahead, turning away from it the further the vehicle is within
        // its room, so that one that can't turn in place reverses out rather than edges in; round the other side when that one
        // is blocked.
        var side = past.Length() < Slight * length ? -Left(toward) : Vector2.Normalize(past);
        var away = Math.Min(Math.Max((room - distance) / passer.Margin, 0f), 1f);
        var round = Vector2.Normalize(side * (1f - away) - toward * away);
        var other = Vector2.Normalize(-side * (1f - away) - toward * away);
        return (clear(round) ? round * length : clear(other) ? other * length : Vector2.Zero, Yield.Around);
    }

    // The part of the move that passes the passer, while the vehicle is closer to it than the distance and moves toward
    // it, or round it on the right (or the left when that is blocked) when it is straight ahead and stands; null otherwise.
    private static Vector2? Pressing(Vector2 position, Vector2 move, Passer passer, float within, Func<Vector2, bool> clear)
    {
        var to = passer.Position - position;
        var distance = to.Length();
        if (distance == 0f || distance >= within)
            return null;
        var toward = to / distance;
        var into = Vector2.Dot(move, toward);
        if (into <= 0f)
            return null;
        var past = move - toward * into;
        if (past.Length() >= Slight * move.Length())
            return past;
        if (passer.Velocity.Length() >= Moving)
            return Vector2.Zero;
        var right = -Left(toward);
        return clear(right) ? right * move.Length() : clear(-right) ? -right * move.Length() : Vector2.Zero;
    }

    /// <summary>
    ///     True when settled passers hold the goal and the vehicle at <paramref name="position" />, whose hull reaches
    ///     <paramref name="reach" />, is as near them as it gets: within the room and another <see cref="Margin" /> of one of
    ///     them. Settled passers hold the goal when one has it within that distance, and with it each settled or held passer
    ///     within that distance of one holding it, so a goal held by one holds it for a crowd; held ones alone hold nothing.
    /// </summary>
    public static bool Holds(Vector2 goal, Vector2 position, float reach, IEnumerable<Passer> passers)
    {
        var standing = passers.Where(passer => passer.Settled || passer.Held).ToList();
        var holding = standing.Where(passer => passer.Settled && Vector2.Distance(passer.Position, goal) < reach + passer.Reach + passer.Margin + Margin).ToList();
        for (var i = 0; i < holding.Count; i++)
        {
            var near = holding[i];
            holding.AddRange(standing.Where(passer => !holding.Contains(passer) &&
                                                     Vector2.Distance(passer.Position, near.Position) < passer.Reach + near.Reach + near.Margin + Margin));
        }

        return holding.Any(passer => Vector2.Distance(passer.Position, position) < reach + passer.Reach + passer.Margin + Margin);
    }

    private static Vector2 Left(Vector2 way) => new(-way.Y, way.X);

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}
