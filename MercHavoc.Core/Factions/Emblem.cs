using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Factions;

/// <summary>A faction's emblem: a picture of <see cref="Size" /> by <see cref="Size" /> pixels, each lit or not.</summary>
/// <param name="Rows">Its rows from the top, with a <c>#</c> for a lit pixel and a <c>.</c> for another.</param>
public sealed record Emblem(IReadOnlyList<string> Rows)
{
    /// <summary>The pixels along each side.</summary>
    public const int Size = 11;

    /// <summary>What <see cref="Rows" /> have to be.</summary>
    public const string Rule = "must be 11 rows of 11 pixels, each # or .";

    /// <summary>Whether the pixel at <paramref name="x" /> from the left and <paramref name="y" /> from the top is lit.</summary>
    public bool this[int x, int y] => Rows[y][x] == '#';

    /// <summary>True when <paramref name="rows" /> make an emblem.</summary>
    public static bool IsValid(IReadOnlyList<string?> rows) => rows.Count == Size && rows.All(r => r?.Length == Size && r.All(c => c is '#' or '.'));
}
