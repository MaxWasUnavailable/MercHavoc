using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Debriefs;

/// <summary>A chassis in a salvage pool: its pieces in stock and picked, and the pieces that assemble a unit.</summary>
/// <param name="Chassis">The chassis' identifier.</param>
/// <param name="InStock">The outfit's pieces of it.</param>
/// <param name="Picked">The pieces of it picked from the pool.</param>
/// <param name="Needed">The pieces that assemble a unit.</param>
public sealed record ChassisAssembly(string Chassis, int InStock, int Picked, int Needed)
{
    /// <summary>The units claiming the picks assembles.</summary>
    public int Units => (InStock + Picked) / Needed;

    /// <summary>The pieces still missing for the next unit after the picks.</summary>
    public int Missing => Needed - (InStock + Picked) % Needed;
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
            throw new InvalidOperationException($"Your share is {Debrief.Picks} piece{(Debrief.Picks == 1 ? "" : "s")}; drop one before picking another.");
        _picked.Add(index);
    }

    /// <summary>Each chassis with pieces in the pool, in pool order, with what claiming the picks would assemble.</summary>
    public IReadOnlyList<ChassisAssembly> Assembly(Company company, SalvageRules rules) =>
        Debrief.SalvagePool
            .Where(salvage => salvage.Kind == SalvageKind.ChassisPiece)
            .Select(salvage => salvage.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(chassis => new ChassisAssembly(chassis, company.ChassisPieces.Count(chassis),
                _picked.Count(i => Debrief.SalvagePool[i] is { Kind: SalvageKind.ChassisPiece } piece &&
                                   string.Equals(piece.Id, chassis, StringComparison.OrdinalIgnoreCase)),
                Math.Max(1, rules.PiecesFor(chassis))))
            .ToList();
}
