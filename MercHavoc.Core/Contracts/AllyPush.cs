using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>A unit of the allies in the field.</summary>
/// <param name="Position">Where it is.</param>
/// <param name="Engaged">True while it fights.</param>
public readonly record struct AllyUnit(Vector2 Position, bool Engaged);

/// <summary>
///     How a contract's allies take their way (<see cref="ContractAllies.Way" />): the place they gather round
///     (<see cref="Lead" />) stands at a point or drives on to the next one, waiting for them while they fight or are behind.
///     They leave the first point on their own and any other only with the outfit near, both once the stage of the next has
///     begun.
/// </summary>
/// <param name="way">The points in order, at least one.</param>
/// <param name="route">The points of the way from one place to another; empty when there is none.</param>
public sealed class AllyPush(IReadOnlyList<Vector2> way, Func<Vector2, Vector2, IReadOnlyList<Vector2>> route)
{
    /// <summary>How long the allies stand at the first point, in seconds, unless the player's unit sets off before.</summary>
    public const double SetOffSeconds = 20;

    /// <summary>How far from where it was the player's unit has set off.</summary>
    public const float PlayerSetsOff = 15f;

    /// <summary>How near the player's unit has to be for the allies to leave a point after the first.</summary>
    public const float OutfitNear = 90f;

    /// <summary>How near the lead a unit is with it.</summary>
    public const float Together = 25f;

    /// <summary>How long a fight keeps the lead where it is, in seconds.</summary>
    public const double PatienceSeconds = 40;

    /// <summary>How fast the lead drives, in units per second.</summary>
    public const float Speed = 7f;

    private readonly Queue<Vector2> _leg = new();
    private double? _since;
    private double? _fightingSince;
    private Vector2? _playerFrom;

    /// <summary>The place the allies gather round.</summary>
    public Vector2 Lead { get; private set; } = way[0];

    /// <summary>The index of the point the allies stand at, or drive to while they advance.</summary>
    public int Point { get; private set; }

    /// <summary>True while the allies drive to a point; false while they stand at one.</summary>
    public bool Advances { get; private set; }

    /// <summary>
    ///     Moves the lead on by <paramref name="delta" /> seconds at <paramref name="time" />, given the farthest point the stage
    ///     lets the allies drive to (<see cref="ContractAllies.FarthestIn" />), those left of them and the player's unit.
    /// </summary>
    public void Update(double time, float delta, int farthest, IReadOnlyList<AllyUnit> units, Vector2? player)
    {
        _since ??= time;
        _playerFrom ??= player;
        if (units.Count == 0)
            return;
        if (!Advances)
        {
            if (Point >= farthest || !SetsOff(time, player))
                return;
            Point++;
            Advances = true;
            foreach (var point in route(Lead, way[Point]).Append(way[Point]))
                _leg.Enqueue(point);
        }

        _fightingSince = units.Any(u => u.Engaged) ? _fightingSince ?? time : null;
        if (time - _fightingSince < PatienceSeconds || 2 * units.Count(u => Vector2.Distance(u.Position, Lead) <= Together) < units.Count)
            return;
        Drive(Speed * delta);
    }

    private bool SetsOff(double time, Vector2? player) =>
        Point == 0
            ? time - _since >= SetOffSeconds || (player is { } at && _playerFrom is { } from && Vector2.Distance(at, from) >= PlayerSetsOff)
            : player is { } near && Vector2.Distance(near, Lead) <= OutfitNear;

    private void Drive(float distance)
    {
        while (_leg.Count > 0)
        {
            var next = _leg.Peek();
            var left = Vector2.Distance(Lead, next);
            if (left > distance)
            {
                Lead += (next - Lead) / left * distance;
                return;
            }

            Lead = _leg.Dequeue();
            distance -= left;
        }

        Advances = false;
    }
}
