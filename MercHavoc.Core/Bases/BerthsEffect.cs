using System.Collections.Generic;

namespace MercHavoc.Core.Bases;

/// <summary>How many units can be in work at once; of several, the highest counts (<see cref="OutfitBase.Berths" />).</summary>
/// <param name="Units">The units.</param>
public sealed record BerthsEffect(int Units) : BaseEffect
{
    /// <inheritdoc />
    public override string Describe() => Units == 1 ? "1 berth" : $"{Units} berths";

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        if (Units < 1)
            yield return "units must be at least 1";
    }
}
