using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Debriefs;

/// <summary>A kind of chassis piece in a salvage pool: its pieces in stock and picked, and the pieces that assemble a unit.</summary>
/// <param name="Piece">What the pieces are of: the chassis, and the variant or none.</param>
/// <param name="InStock">The outfit's pieces of it.</param>
/// <param name="Picked">The pieces of it picked from the pool.</param>
/// <param name="Needed">The pieces that assemble a unit.</param>
public sealed record ChassisAssembly(ChassisPiece Piece, int InStock, int Picked, int Needed)
{
    /// <summary>The pieces of it the outfit has once the picks are claimed.</summary>
    public int Total => InStock + Picked;

    /// <summary>True if the pieces once claimed are enough to assemble a unit.</summary>
    public bool Complete => Total >= Needed;
}

/// <summary>The salvage the player picks from an open debrief's pool, up to the share, before claiming it.</summary>
public sealed class SalvagePicks
{
    private readonly SortedSet<int> _picked = [];

    /// <summary>Creates empty picks for <paramref name="debrief" />.</summary>
    public SalvagePicks(Debrief debrief) => Debrief = debrief;

    /// <summary>The debrief picked from.</summary>
    public Debrief Debrief { get; }

    /// <summary>The indexes picked in the pool, in pool order.</summary>
    public IReadOnlyCollection<int> Picked => _picked;

    /// <summary>How many pieces can still be picked: the share's left, as far as the pool goes.</summary>
    public int Left => Math.Min(Debrief.Picks, Debrief.SalvagePool.Count) - _picked.Count;

    /// <summary>True if the piece at <paramref name="index" /> is picked.</summary>
    public bool Contains(int index) => _picked.Contains(index);

    /// <summary>Picks the piece at <paramref name="index" />, or drops it if it is picked.</summary>
    /// <exception cref="InvalidOperationException">The share is picked already.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The pool has no such piece.</exception>
    public void Toggle(int index)
    {
        if (index < 0 || index >= Debrief.SalvagePool.Count)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The salvage pool has {Debrief.SalvagePool.Count} pieces.");
        if (_picked.Remove(index))
            return;
        if (_picked.Count >= Debrief.Picks)
            throw new InvalidOperationException("No picks left.");
        _picked.Add(index);
    }

    /// <summary>
    ///     Each kind of chassis piece in the pool (a chassis, and the variant or none), in pool order, with what the
    ///     outfit's pieces of it add up to once the picks are claimed. Pieces of different kinds don't count towards each other.
    /// </summary>
    public IReadOnlyList<ChassisAssembly> Assembly(Company company, SalvageRules rules) =>
        Debrief.SalvagePool
            .Where(salvage => salvage.Kind == SalvageKind.ChassisPiece)
            .Select(salvage => salvage.Piece)
            .Distinct()
            .Select(piece => new ChassisAssembly(piece, company.ChassisPieces.Count(piece),
                _picked.Count(i => Debrief.SalvagePool[i] is { Kind: SalvageKind.ChassisPiece } picked && picked.Piece == piece),
                rules.PiecesFor(piece.Chassis)))
            .ToList();
}
