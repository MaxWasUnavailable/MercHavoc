using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Orders;
using MercHavoc.Core.Factions;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Carries out every order as given, closing in on opponents to a distance as far as the vehicle's weapons left to fire
///     allow (<see cref="FightingDistance" />) and standing apart from its side's other vehicles there.
/// </summary>
/// <param name="distance">The distance to fight at.</param>
internal sealed class FightingBehaviour(double distance) : IAiBehaviour
{
    private const float Spacing = 6f;

    /// <inheritdoc />
    public AiTuning Tuning { get; private set; } = AiTuning.Default with { EngageDistance = (float)distance, EngageSpacing = Spacing };

    /// <inheritdoc />
    public AiOrder Decide(AiOrder ordered, AiSituation situation)
    {
        var reached = FightingDistance.Of(distance, situation.Weapons.Select(weapon => new WeaponReach(weapon.Reach, weapon.Damage)).ToList());
        Tuning = Tuning with { EngageDistance = (float)reached };
        return ordered;
    }
}
