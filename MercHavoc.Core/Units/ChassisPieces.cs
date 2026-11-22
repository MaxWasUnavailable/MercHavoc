using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Units;

/// <summary>
///     What a chassis piece is of: a chassis, and the variant it was salvaged from or none for the base chassis. Pieces
///     count towards a unit only with pieces of the same chassis and variant. Identifiers match ignoring case.
/// </summary>
/// <param name="Chassis">The game's identifier of the chassis.</param>
/// <param name="Variant">The id of the variant, or null for the base chassis.</param>
public sealed record ChassisPiece(string Chassis, string? Variant = null)
{
    /// <inheritdoc />
    public bool Equals(ChassisPiece? other) =>
        other is not null && string.Equals(Chassis, other.Chassis, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Variant, other.Variant, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override int GetHashCode() =>
        HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Chassis), Variant == null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(Variant));
}

/// <summary>A number of chassis pieces of one kind.</summary>
/// <param name="Piece">What the pieces are of.</param>
/// <param name="Count">How many there are.</param>
public sealed record ChassisPieceCount(ChassisPiece Piece, int Count);

/// <summary>The outcome of assembling a unit from chassis pieces. A refused assembly changes nothing.</summary>
/// <param name="Piece">What the pieces are of.</param>
/// <param name="InStock">The pieces of it in stock before assembling.</param>
/// <param name="Needed">The pieces that assemble a unit.</param>
/// <param name="Unit">The unit assembled, or null if the stock held less than a full set.</param>
public sealed record AssemblyOutcome(ChassisPiece Piece, int InStock, int Needed, UnitInstance? Unit)
{
    /// <summary>True if the unit was assembled.</summary>
    public bool Succeeded => Unit != null;
}

/// <summary>The chassis pieces an outfit keeps, counted per chassis and variant.</summary>
public sealed class ChassisPieceStock
{
    private readonly Dictionary<ChassisPiece, int> _counts = new();

    /// <summary>Creates a stock holding <paramref name="pieces" />; entries for the same piece add up.</summary>
    /// <exception cref="ArgumentException">An entry has a count below zero.</exception>
    public ChassisPieceStock(IEnumerable<ChassisPieceCount> pieces)
    {
        foreach (var entry in pieces)
        {
            if (entry.Count < 0)
                throw new ArgumentException($"Pieces of '{entry.Piece.Chassis}' can't be negative", nameof(pieces));
            Add(entry.Piece, entry.Count);
        }
    }

    /// <summary>The pieces in stock with their counts.</summary>
    public IReadOnlyList<ChassisPieceCount> Items => _counts.Where(entry => entry.Value > 0).Select(entry => new ChassisPieceCount(entry.Key, entry.Value)).ToList();

    /// <summary>How many pieces of <paramref name="piece" /> are in stock.</summary>
    public int Count(ChassisPiece piece) => _counts.TryGetValue(piece, out var count) ? count : 0;

    internal void Add(ChassisPiece piece, int count)
    {
        if (count != 0)
            _counts[piece] = Count(piece) + count;
    }
}
