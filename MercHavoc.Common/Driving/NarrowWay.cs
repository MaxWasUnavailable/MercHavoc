namespace MercHavoc.Common.Driving;

/// <summary>What a squad member keeps.</summary>
public enum PlaceKept
{
    /// <summary>Neither its slot nor its place in the file is in reach.</summary>
    None = -1,

    /// <summary>Its slot of the arc.</summary>
    Slot = 0,

    /// <summary>Its place in the file behind the leader.</summary>
    File = 1
}

/// <summary>
///     Whether a squad member keeps its slot or, while walls leave no room for it, its place in the file behind the leader. Each
///     member files by itself, and goes back to its slot once that has been in reach for <see cref="ClearTime" /> seconds. While
///     the leader stands it stays with the one it keeps for as long as that is in reach.
/// </summary>
public sealed class NarrowWay
{
    /// <summary>How long a slot is in reach before a member that files goes back to it, in seconds.</summary>
    public const float ClearTime = 1.5f;

    private float? _clearSince;

    /// <summary>What the member keeps.</summary>
    public PlaceKept Kept { get; private set; } = PlaceKept.None;

    /// <summary>
    ///     Chooses at <paramref name="time" /> what the member keeps, by whether its <paramref name="slot" /> and its place in the
    ///     <paramref name="file" /> are in reach and the leader is <paramref name="still" />.
    /// </summary>
    public PlaceKept Choose(float time, bool slot, bool file, bool still)
    {
        _clearSince = slot ? _clearSince ?? time : null;
        if (Kept == PlaceKept.File && file && (still || !slot || time - _clearSince < ClearTime))
            return Kept;
        return Kept = slot ? PlaceKept.Slot : file ? PlaceKept.File : PlaceKept.None;
    }

    /// <summary>Forgets what the member kept, as when it has kept no place for a while.</summary>
    public void Reset()
    {
        Kept = PlaceKept.None;
        _clearSince = null;
    }
}
