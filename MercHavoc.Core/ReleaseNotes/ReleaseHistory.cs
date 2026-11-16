using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.ReleaseNotes;

/// <summary>
///     One version's release notes: its <see cref="Date" /> (<c>yyyy-MM-dd</c>, or <see cref="UnreleasedDate" />), the
///     player-facing highlights and generic lines such as "Bug fixes".
/// </summary>
public sealed record Release(string Version, string Date, IReadOnlyList<string> Highlights, IReadOnlyList<string> General)
{
    /// <summary>The date of a version that hasn't been released yet.</summary>
    public const string UnreleasedDate = "unreleased";

    public bool Unreleased => Date == UnreleasedDate;
}

/// <summary>The release notes of every version, newest first.</summary>
public sealed class ReleaseHistory
{
    public ReleaseHistory(IReadOnlyList<Release> releases) => Releases = releases;

    public IReadOnlyList<Release> Releases { get; }

    /// <summary>The releases with <paramref name="version" />'s first, if it has notes, and the others in order.</summary>
    public IReadOnlyList<Release> StartingWith(string version) =>
        Releases.Where(r => r.Version == version).Concat(Releases.Where(r => r.Version != version)).ToList();
}
