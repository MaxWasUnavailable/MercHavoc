using MercHavoc.Allies;
using MercHavoc.Common.Orders;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Fights as its faction's vehicles do (<see cref="FightingBehaviour" />), but engages only what it sees, and goes back to
///     its leader when a fight has drawn it farther than <see cref="Leash" /> from it.
/// </summary>
internal sealed class AlliedBehaviour : IAiBehaviour
{
    private const float Leash = 45f;
    private const float Returned = 20f;

    private readonly FightingBehaviour _fighting;
    private bool _returns;

    /// <param name="distance">The distance to fight at.</param>
    public AlliedBehaviour(double distance)
    {
        _fighting = new FightingBehaviour(distance);
        Tuning = Seeing(_fighting.Tuning);
    }

    /// <inheritdoc />
    public AiTuning Tuning { get; private set; }

    /// <inheritdoc />
    public AiOrder Decide(AiOrder ordered, AiSituation situation)
    {
        var order = _fighting.Decide(ordered, situation);
        Tuning = Seeing(_fighting.Tuning);
        _returns = situation.LeaderDistance > (_returns ? Returned : Leash);
        return order == AiOrder.Engage && _returns ? AiOrder.Follow : order;
    }

    private static AiTuning Seeing(AiTuning tuning) => tuning with { EngageSearchRadius = tuning.DetectionRadius };
}
