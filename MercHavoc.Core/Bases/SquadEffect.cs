using System.Collections.Generic;

namespace MercHavoc.Core.Bases;

/// <summary>How many units the outfit fields in one squad; of several, the highest counts (<see cref="OutfitBase.SquadLimit" />).</summary>
/// <param name="Units">The units, the main unit included.</param>
public sealed record SquadEffect(int Units) : BaseEffect
{
    /// <inheritdoc />
    public override string Describe() => $"Squad of {Units}";

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        if (Units < 1)
            yield return "units must be at least 1";
    }
}
