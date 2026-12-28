namespace MercHavoc.Common.Driving;

/// <summary>
///     Whether a squad member stays where it is instead of finishing its way to its place. It starts to stay when it has to
///     give way while the leader stands, out of the leader's line of fire, at most one follow distance from its place and at least
///     <see cref="Clear" /> from the leader. It stays until one of the first three stops holding, its place among them, so it
///     is never left far from it.
/// </summary>
public sealed class SquadStay
{
    /// <summary>The nearest to the leader that a member stays, in follow distances.</summary>
    public const float Clear = 0.75f;

    /// <summary>True while the member stays where it is.</summary>
    public bool Stays { get; private set; }

    /// <summary>
    ///     Decides for a member <paramref name="fromLeader" /> from its leader and <paramref name="fromPlace" /> from its place,
    ///     with the leader <paramref name="still" /> and the member <paramref name="inLine" /> of its fire or
    ///     <paramref name="hampered" /> by having to give way.
    /// </summary>
    public bool Step(bool still, bool inLine, bool hampered, float fromLeader, float fromPlace, float followDistance) =>
        Stays = still && !inLine && fromPlace <= followDistance &&
                (Stays || hampered && fromLeader >= Clear * followDistance);

    /// <summary>Sends the member on its way again.</summary>
    public void Reset() => Stays = false;
}
