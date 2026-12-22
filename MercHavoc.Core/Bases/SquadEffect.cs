using System.Collections.Generic;

namespace MercHavoc.Core.Bases;

/// <summary>How many units the outfit fields in one squad; of several, the highest counts (<see cref="OutfitBase.SquadLimit" />).</summary>
/// <param name="Units">The units, the main unit included; at most <see cref="MaxUnits" />.</param>
public sealed record SquadEffect(int Units) : BaseEffect
{
    /// <summary>The largest squad the squad selection, the mission HUD and the contracts' squad caps are made for.</summary>
    public const int MaxUnits = 4;

    /// <inheritdoc />
    public override string Describe() => $"Squad of {Units}";

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        if (Units is < 1 or > MaxUnits)
            yield return $"units must be from 1 to {MaxUnits}";
    }
}
