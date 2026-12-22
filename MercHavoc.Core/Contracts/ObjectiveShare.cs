using System;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>The pieces of one of the mission's own objectives: the targets it has to collect or destroy.</summary>
/// <param name="Total">The pieces it has.</param>
/// <param name="Done">Those collected or destroyed so far.</param>
/// <param name="Lost">Those that can't be done any more.</param>
public readonly record struct PieceTally(int Total, int Done, int Lost);

/// <summary>How many of its pieces one of the mission's own objectives requires; those beyond pay on their own (<see cref="RestTerms" />).</summary>
/// <param name="Count">The pieces it has.</param>
/// <param name="Need">The pieces that complete it, fewer than <paramref name="Count" />.</param>
public sealed record ObjectiveShare(int Count, int Need)
{
    /// <summary>The pieces beyond the share.</summary>
    [JsonIgnore]
    public int Rest => Count - Need;

    /// <summary>The HUD counter's progress of <see cref="Need" />.</summary>
    public int Progress(PieceTally pieces) => Math.Min(pieces.Done, Need);

    /// <summary>Where the objective stands: completed once the share is done, failed once too few pieces are left for it.</summary>
    public ObjectiveCheckState State(PieceTally pieces) =>
        pieces.Done >= Need ? ObjectiveCheckState.Completed
        : pieces.Total - pieces.Lost < Need ? ObjectiveCheckState.Failed
        : ObjectiveCheckState.Active;
}

/// <summary>What a rest objective counts: the pieces of another objective beyond its share, each of which pays.</summary>
/// <param name="Of">The id of the mission's own objective with the share.</param>
/// <param name="Share">Its share.</param>
public sealed record RestTerms(string Of, ObjectiveShare Share)
{
    /// <summary>The pieces beyond the share.</summary>
    [JsonIgnore]
    public int Pieces => Share.Rest;

    /// <summary>The pieces of <paramref name="tally" /> done beyond the share.</summary>
    public int Done(PieceTally tally) => Math.Min(Pieces, Math.Max(0, tally.Done - Share.Need));
}
