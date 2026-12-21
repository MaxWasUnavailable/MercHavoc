using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     How escorted units walk: in file behind the player's unit and its squad (<see cref="FollowDistance" />), each
///     standing while within its distance and in sight of whom it follows (<see cref="Place" />), and a unit within
///     <see cref="HomeRadius" /> of its destination is home. Units bound for the extraction have at least
///     <see cref="LeastWalk" /> to go from the drop where the map allows it.
/// </summary>
public static class EscortWalk
{
    /// <summary>How far from the squad's drop the extraction of a contract escorting units to it is, where the map has one so far.</summary>
    public const float LeastWalk = 200f;

    /// <summary>How far from its destination a unit is home.</summary>
    public const float HomeRadius = 45f;

    /// <summary>
    ///     How far behind whom it follows the unit at <paramref name="place" /> in the file (from 0) walks: the first at the
    ///     squad's follow distance <paramref name="squadDistance" /> behind the player's unit, and a <paramref name="spacing" />
    ///     further while <paramref name="squadmates" /> follow it, so it walks behind the squadmate straight behind the
    ///     player's unit; each other the spacing behind the one ahead.
    /// </summary>
    public static float FollowDistance(int place, float squadDistance, bool squadmates, float spacing) =>
        place > 0 ? spacing : squadmates ? squadDistance + spacing : squadDistance;

    /// <summary>
    ///     Where a unit at <paramref name="at" /> following one at <paramref name="ahead" /> at <paramref name="distance" />
    ///     walks to: where it stands while within half that distance, or within it and in sight of the one ahead
    ///     (<paramref name="inSight" /> tells whether no obstacle stands between two points); else the point that far from the
    ///     one ahead on its side, or the one ahead itself when an obstacle stands between them.
    /// </summary>
    public static Vector2 Place(Vector2 ahead, Vector2 at, float distance, Func<Vector2, Vector2, bool> inSight)
    {
        var away = at - ahead;
        var length = away.Length();
        if (length <= distance * 0.5f || length <= distance && inSight(at, ahead))
            return at;
        var point = ahead + away / length * distance;
        return inSight(ahead, point) ? point : ahead;
    }

    /// <summary>True when a unit at <paramref name="at" /> is home at <paramref name="destination" />.</summary>
    public static bool IsHome(Vector2 at, Vector2 destination) => Vector2.Distance(at, destination) <= HomeRadius;

    /// <summary>
    ///     What the player is told the unit <paramref name="number" /> (from 1) of <paramref name="count" /> is called: the
    ///     variant's short name, numbered when there are several.
    /// </summary>
    public static string Name(string shortName, int number, int count) => count == 1 ? shortName : $"{shortName} #{number}";

    /// <summary>
    ///     The index of the extraction among <paramref name="exits" /> (at least one) for a squad dropped at
    ///     <paramref name="drop" />: one of those at least <see cref="LeastWalk" /> from it, picked by <paramref name="roll" />
    ///     (0 to 1), else the farthest.
    /// </summary>
    public static int Exit(Vector2 drop, IReadOnlyList<Vector2> exits, double roll)
    {
        var far = Enumerable.Range(0, exits.Count).Where(i => Vector2.Distance(drop, exits[i]) >= LeastWalk).ToList();
        if (far.Count > 0)
            return far[Math.Min(far.Count - 1, (int)(roll * far.Count))];
        return Enumerable.Range(0, exits.Count).OrderByDescending(i => Vector2.Distance(drop, exits[i])).First();
    }
}

/// <summary>
///     Whether the enemy goes for escorted units stranded at a work objective: only once the player's unit has come within
///     <see cref="Near" /> of them, and from then on. Until then no enemy notices them, and assault waves and hunting squads
///     hold.
/// </summary>
public sealed class StrandedWaves
{
    /// <summary>How near the player's unit comes before waves go for the stranded units: the game's spawn distance.</summary>
    public const float Near = 175f;

    /// <summary>True once waves go for the units.</summary>
    public bool Drawn { get; private set; }

    /// <summary>True while units, stranded when <paramref name="stranded" />, go unnoticed by the enemy: stranded and not yet drawn.</summary>
    public bool Unnoticed(bool stranded) => stranded && !Drawn;

    /// <summary>
    ///     True while waves and hunters wait for the player's unit: the units are <paramref name="stranded" />, not yet drawn,
    ///     and some are on their way (<paramref name="onWay" />), so a group with every unit lost holds nothing.
    /// </summary>
    public bool Waiting(bool stranded, int onWay) => Unnoticed(stranded) && onWay > 0;

    /// <summary>Takes the distance from the player's unit to the nearest unit (null when either is unknown); returns <see cref="Drawn" />.</summary>
    public bool Update(float? playerDistance)
    {
        if (playerDistance <= Near)
            Drawn = true;
        return Drawn;
    }
}

/// <summary>
///     Where a squad that closes on the player's unit steers: nowhere while escorted units stranded at a work objective
///     wait for the player's unit (<see cref="StrandedWaves" />), so it holds where it is rather than crossing them on its
///     way, else the player's unit.
/// </summary>
public static class HuntAim
{
    /// <summary>The point the squad steers at, the player's unit at <paramref name="player" /> (null when there is none); null when it holds.</summary>
    public static Vector2? Target(bool strandedWaiting, Vector2? player) => strandedWaiting ? null : player;
}

/// <summary>
///     Where an assaulting squad steers: the standing site nearest it; with none, where a hunting squad does
///     (<see cref="HuntAim" />).
/// </summary>
public static class AssaultAim
{
    /// <summary>
    ///     The point a squad at <paramref name="from" /> steers at among <paramref name="sites" /> and the player's unit at
    ///     <paramref name="player" /> (null when there is none); null when it holds.
    /// </summary>
    public static Vector2? Target(Vector2 from, IReadOnlyCollection<Vector2> sites, bool strandedWaiting, Vector2? player) =>
        sites.Count > 0 ? sites.OrderBy(s => Vector2.Distance(s, from)).First() : HuntAim.Target(strandedWaiting, player);
}

/// <summary>
///     Whether an escorted unit is stuck and is to be moved along its way: one that is to walk and hasn't got
///     <see cref="Progress" /> units from where it was for <see cref="Window" /> seconds is stuck, and is moved once the
///     player's unit is more than <see cref="PlayerClear" /> from it.
/// </summary>
public sealed class EscortStall
{
    /// <summary>How long a unit that is to walk can get nowhere before it is stuck, in seconds.</summary>
    public const double Window = 8;

    /// <summary>How far a unit has to get within <see cref="Window" /> to count as walking.</summary>
    public const float Progress = 3f;

    /// <summary>How far from a stuck unit the player's unit has to be before it is moved.</summary>
    public const float PlayerClear = 60f;

    /// <summary>How far along its way a stuck unit is moved.</summary>
    public const float Step = 14f;

    private double? _since;
    private Vector2 _from;

    /// <summary>
    ///     Takes the unit's position <paramref name="at" /> at <paramref name="now" />, whether it is to walk now
    ///     (<paramref name="walking" />: it follows and is farther than its follow distance from whom it follows) and the distance
    ///     of the player's unit (null when there is none); true when it is to be moved now, after which it is watched afresh.
    /// </summary>
    public bool Update(double now, Vector2 at, bool walking, float? playerDistance)
    {
        if (!walking)
        {
            _since = null;
            return false;
        }

        if (_since is not { } since || Vector2.Distance(at, _from) >= Progress)
        {
            _since = now;
            _from = at;
            return false;
        }

        if (now - since < Window || playerDistance is not > PlayerClear)
            return false;
        _since = null;
        return true;
    }
}
