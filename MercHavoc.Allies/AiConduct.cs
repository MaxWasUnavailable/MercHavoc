using System.Linq;
using MercHavoc.Common.Orders;

namespace MercHavoc.Allies;

/// <summary>
///     How an AI vehicle acts now. Its order, what its <see cref="IAiBehaviour" /> makes of it, that behaviour's tuning and the
///     vehicle's stance (<see cref="StanceRules" />) come together here and nowhere else: the driver and its squad read what the
///     vehicle does, where it stands for it and its tuning from here. Without a stance that is the behaviour's own decision and
///     tuning.
/// </summary>
internal sealed class AiConduct
{
    private readonly HeavyFire _heavyFire = new();
    private Conduct _now;
    private float[] _reaches = [];
    private AiTuning? _base;
    private AiTuning? _tuning;
    private Stance? _stance;

    /// <summary>The vehicle's stance; null to carry out its orders as they are. Setting the one it has changes nothing.</summary>
    public Stance? Stance
    {
        get => _stance;
        set
        {
            if (value == _stance)
                return;
            _stance = value;
            _base = null;
            _heavyFire.Reset();
        }
    }

    /// <summary>What the vehicle does.</summary>
    public AiOrder Drive => _now.Drive;

    /// <summary>Where the vehicle stands for it.</summary>
    public Footing Footing => _now.Footing;

    /// <summary>
    ///     Decides how the vehicle acts on <paramref name="order" /> in its <paramref name="situation" /> and its
    ///     <paramref name="contact" /> with an opponent, whose heavy fire is told here from the vehicle's
    ///     <paramref name="condition" /> (its health, armor and shield left as a part of full) at <paramref name="time" />.
    /// </summary>
    public void Decide(IAiBehaviour behaviour, AiOrder order, AiSituation situation, Contact contact, float condition, float time)
    {
        var decided = behaviour.Decide(order, situation);
        if (_stance == null)
        {
            _now = new Conduct(decided, Footing.Ordered);
            return;
        }

        _reaches = situation.Weapons.Select(weapon => weapon.Reach).ToArray();
        _base = null;
        _now = StanceRules.Of(decided, _stance, contact with { UnderHeavyFire = _heavyFire.Observe(time, condition) }, _now);
    }

    /// <summary>The ranges and limits the vehicle fights and moves by: <paramref name="behaviour" />'s, as the stance changes them.</summary>
    public AiTuning Tuning(IAiBehaviour behaviour)
    {
        var tuning = behaviour.Tuning;
        if (_stance == null)
            return tuning;
        if (ReferenceEquals(tuning, _base) && _tuning != null)
            return _tuning;
        _base = tuning;
        return _tuning = tuning with { EngageDistance = StanceRules.EngageDistance(_stance, tuning.EngageDistance, tuning.DetectionRadius, _reaches) };
    }
}
