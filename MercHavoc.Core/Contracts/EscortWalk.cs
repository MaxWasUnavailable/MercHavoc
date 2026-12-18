using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     How escorted units walk: the first follows the player's unit at <see cref="LeadDistance" />, each other the one
///     ahead of it at <see cref="FileDistance" />, and a unit within <see cref="HomeRadius" /> of its destination is home.
/// </summary>
public static class EscortWalk
{
    /// <summary>How far from its destination a unit is home.</summary>
    public const float HomeRadius = 45f;

    /// <summary>How far behind the player's unit the first unit of the file walks.</summary>
    public const float LeadDistance = 28f;

    /// <summary>How far behind the unit ahead of it each other unit walks.</summary>
    public const float FileDistance = 11f;

    /// <summary>How far behind whom it follows the unit at <paramref name="place" /> in the file (from 0) walks.</summary>
    public static float FollowDistance(int place) => place == 0 ? LeadDistance : FileDistance;

    /// <summary>True when a unit at <paramref name="at" /> is home at <paramref name="destination" />.</summary>
    public static bool IsHome(Vector2 at, Vector2 destination) => Vector2.Distance(at, destination) <= HomeRadius;

    /// <summary>
    ///     What the player is told the unit <paramref name="number" /> (from 1) of <paramref name="count" /> is called: the
    ///     variant's short name, numbered when there are several.
    /// </summary>
    public static string Name(string shortName, int number, int count) => count == 1 ? shortName : $"{shortName} #{number}";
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
