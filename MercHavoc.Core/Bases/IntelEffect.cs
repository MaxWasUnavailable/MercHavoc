using System.Collections.Generic;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Bases;

/// <summary>How much contracts tell of their force (<see cref="ForceIntel" />); of several, the highest counts (<see cref="OutfitBase.Intel" />).</summary>
/// <param name="Level">The level, from 1 to <see cref="ForceIntel.MaxLevel" />.</param>
public sealed record IntelEffect(int Level) : BaseEffect
{
    /// <inheritdoc />
    public override string Describe() => Level switch
    {
        1 => "Rough enemy strength",
        2 => "Enemy strength and heaviest unit",
        _ => "Enemy strength, heaviest unit and reinforcements"
    };

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        if (Level is < 1 or > ForceIntel.MaxLevel)
            yield return $"level must be from 1 to {ForceIntel.MaxLevel}";
    }
}
