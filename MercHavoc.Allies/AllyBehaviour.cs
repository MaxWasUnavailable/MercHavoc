namespace MercHavoc.Allies;

/// <summary>What an allied unit has been ordered to do.</summary>
public enum AllyOrder
{
    /// <summary>Keep near the leader, firing on enemies in reach.</summary>
    Follow,

    /// <summary>Close in on the nearest known enemy, or follow the leader while there is none.</summary>
    Engage,

    /// <summary>Stay where the order was given, firing on enemies in reach.</summary>
    Hold
}

/// <summary>The ranges and limits an allied unit fights and moves by.</summary>
/// <param name="DetectionRadius">Enemies within this distance and in sight are fired on.</param>
/// <param name="EngageSearchRadius">How far an engaging unit looks for an enemy to close in on.</param>
/// <param name="EngageStandoff">An engaging unit stops closing in on a visible enemy at this fraction of the detection radius.</param>
/// <param name="FireConeDegrees">A weapon fires when the target is within this angle of its aim.</param>
/// <param name="FollowDistance">How far behind the leader a following unit keeps.</param>
public sealed record AllyTuning(
    float DetectionRadius = 60f,
    float EngageSearchRadius = 150f,
    float EngageStandoff = 0.6f,
    float FireConeDegrees = 12f,
    float FollowDistance = 12f)
{
    /// <summary>The tuning of a unit without a personality.</summary>
    public static AllyTuning Default { get; } = new();
}

/// <summary>An allied unit's situation when it decides what to act on.</summary>
/// <param name="HealthFraction">Health left as a fraction of full.</param>
/// <param name="HasTarget">True if it knows of an enemy.</param>
/// <param name="LeaderDistance">Distance to the leader, or null without one.</param>
public sealed record AllySituation(float HealthFraction, bool HasTarget, float? LeaderDistance);

/// <summary>
///     How an allied unit carries out its orders: the ranges it fights by, and the order it acts on given the one it
///     has. Pilot personalities implement it; e.g. a cautious pilot falls back to <see cref="AllyOrder.Follow" /> when
///     badly hurt.
/// </summary>
public interface IAllyBehaviour
{
    /// <summary>The ranges and limits the unit fights and moves by.</summary>
    AllyTuning Tuning { get; }

    /// <summary>The order the unit acts on now; called a few times per second.</summary>
    AllyOrder Decide(AllyOrder ordered, AllySituation situation);
}

/// <summary>Carries out every order as given, with <see cref="AllyTuning.Default" />.</summary>
public sealed class StandardBehaviour : IAllyBehaviour
{
    /// <summary>The shared instance.</summary>
    public static StandardBehaviour Instance { get; } = new();

    /// <inheritdoc />
    public AllyTuning Tuning => AllyTuning.Default;

    /// <inheritdoc />
    public AllyOrder Decide(AllyOrder ordered, AllySituation situation) => ordered;
}

/// <summary>An allied unit's health pools and whether it was destroyed.</summary>
public sealed record AllyStatus(float Health, float MaxHealth, float Armor, float MaxArmor, float Shield, float MaxShield, bool Destroyed, int HitsTaken)
{
    /// <summary>Health left as a fraction of full.</summary>
    public float HealthFraction => MaxHealth <= 0f ? 0f : Health / MaxHealth;

    /// <summary>Armor left as a fraction of full; 1 for a unit without armor.</summary>
    public float ArmorFraction => MaxArmor <= 0f ? 1f : Armor / MaxArmor;
}
