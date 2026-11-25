using System.Collections.Generic;

namespace MercHavoc.Allies;

/// <summary>What an AI vehicle has been ordered to do.</summary>
public enum AiOrder
{
    /// <summary>Keep near the leader, firing on opponents in reach.</summary>
    Follow,

    /// <summary>Close in on the nearest known opponent, or follow the leader while there is none.</summary>
    Engage,

    /// <summary>Stay where the order was given, firing on opponents in reach.</summary>
    Hold
}

/// <summary>The ranges and limits an AI vehicle fights and moves by.</summary>
/// <param name="DetectionRadius">Opponents within this distance and in sight are fired on.</param>
/// <param name="EngageSearchRadius">How far an engaging vehicle looks for an opponent to close in on.</param>
/// <param name="EngageDistance">An engaging vehicle stops closing in on a visible opponent within this distance.</param>
/// <param name="EngageSpacing">How far an engaging vehicle stands from its side's others once it stops closing in; 0 for no matter how near.</param>
/// <param name="FireConeDegrees">A weapon fires when the target is within this angle of its aim.</param>
/// <param name="FollowDistance">How far from the leader a following vehicle's formation slot is.</param>
/// <param name="RoamRadius">How far from its slot a following vehicle roams while the leader stands still; 0 for not at all.</param>
/// <param name="Speed">The part of its full speed the vehicle drives at; 0 to stand where it is.</param>
public sealed record AiTuning(
    float DetectionRadius = 60f,
    float EngageSearchRadius = 150f,
    float EngageDistance = 36f,
    float EngageSpacing = 0f,
    float FireConeDegrees = 12f,
    float FollowDistance = 12f,
    float RoamRadius = 8f,
    float Speed = 1f)
{
    /// <summary>The tuning of a vehicle without a personality.</summary>
    public static AiTuning Default { get; } = new();
}

/// <summary>A weapon of an AI vehicle.</summary>
/// <param name="Reach">How far its shots reach; infinite without a known limit.</param>
/// <param name="Damage">The damage per second it deals on paper while firing, reloads included, before <see cref="AiVehicle.ScaleDamage" />.</param>
public sealed record AiWeapon(float Reach, float Damage);

/// <summary>An AI vehicle's situation when it decides what to act on.</summary>
/// <param name="HealthFraction">Health left as a fraction of full.</param>
/// <param name="HasTarget">True if it knows of an opponent.</param>
/// <param name="LeaderDistance">Distance to the leader, or null without one.</param>
/// <param name="Weapons">Its weapons left to fire.</param>
public sealed record AiSituation(float HealthFraction, bool HasTarget, float? LeaderDistance, IReadOnlyCollection<AiWeapon> Weapons);

/// <summary>
///     How an AI vehicle carries out its orders: the ranges it fights by, and the order it acts on given the one it has.
///     Pilot personalities implement it; e.g. a cautious pilot falls back to <see cref="AiOrder.Follow" /> when badly
///     hurt.
/// </summary>
public interface IAiBehaviour
{
    /// <summary>The ranges and limits the vehicle fights and moves by.</summary>
    AiTuning Tuning { get; }

    /// <summary>The order the vehicle acts on now; called a few times per second.</summary>
    AiOrder Decide(AiOrder ordered, AiSituation situation);
}

/// <summary>Carries out every order as given, with <see cref="AiTuning.Default" />.</summary>
public sealed class StandardBehaviour : IAiBehaviour
{
    /// <summary>The shared instance.</summary>
    public static StandardBehaviour Instance { get; } = new();

    /// <inheritdoc />
    public AiTuning Tuning => AiTuning.Default;

    /// <inheritdoc />
    public AiOrder Decide(AiOrder ordered, AiSituation situation) => ordered;
}

/// <summary>Drives up to the leader whatever the vehicle meets, firing on opponents in reach on the way.</summary>
public sealed class DrivingBehaviour : IAiBehaviour
{
    /// <inheritdoc />
    public AiTuning Tuning { get; private set; } = AiTuning.Default with { FollowDistance = 0f, RoamRadius = 0f };

    /// <summary>The part of its full speed the vehicle drives at; 0 to stand where it is.</summary>
    public float Speed
    {
        get => Tuning.Speed;
        set => Tuning = Tuning with { Speed = value };
    }

    /// <inheritdoc />
    public AiOrder Decide(AiOrder ordered, AiSituation situation) => AiOrder.Follow;
}

/// <summary>An AI vehicle's health pools and whether it was destroyed.</summary>
public sealed record AiStatus(float Health, float MaxHealth, float Armor, float MaxArmor, float Shield, float MaxShield, bool Destroyed, int HitsTaken)
{
    /// <summary>Health left as a fraction of full.</summary>
    public float HealthFraction => MaxHealth <= 0f ? 0f : Health / MaxHealth;

    /// <summary>Armor left as a fraction of full; 1 for a vehicle without armor.</summary>
    public float ArmorFraction => MaxArmor <= 0f ? 1f : Armor / MaxArmor;
}
