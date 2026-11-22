using System.Linq;
using AI.Commanding;
using MercHavoc.Allies;
using MercHavoc.Common.Requirements;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     An enemy unit of either kind: a game unit, by its <see cref="CoreComponent" />, or an enemy-side player vehicle
///     under AI (<see cref="AiVehicle" />). It is keyed by the instance id of its core or vehicle, which stays valid once
///     the object is gone.
/// </summary>
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._coreName))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._essentialComponents))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(Unit), nameof(Unit._unitPosition))]
internal sealed class EnemyUnit
{
    private EnemyUnit(CoreComponent? core, AiVehicle? vehicle, int id)
    {
        Core = core;
        Vehicle = vehicle;
        Id = id;
    }

    /// <summary>The unit's core; null for a vehicle, or once the unit's object is gone.</summary>
    public CoreComponent? Core { get; }

    /// <summary>The unit's AI vehicle; null for a game unit, or once the vehicle is gone.</summary>
    public AiVehicle? Vehicle { get; }

    /// <summary>The instance id of the unit's core or vehicle.</summary>
    public int Id { get; }

    /// <summary>
    ///     True until the unit's death has run (its core's <see cref="CoreComponent.CoreDeath" />, or its vehicle's
    ///     <see cref="HealthHandler.OnDeath" />, <see cref="EnemyUnits.Fighting" />); false once its object is gone.
    /// </summary>
    public bool Alive => Core != null ? !Core._onDeathInvoked : Vehicle != null && EnemyUnits.Fighting(Vehicle);

    /// <summary>The unit's name: its core's name, or the vehicle's kill name (<see cref="EnemyVehicles.NameOf" />).</summary>
    public string Name => Core != null ? Core._coreName : Vehicle != null ? EnemyVehicles.NameOf(Vehicle) : "gone";

    /// <summary>The object of the unit's core or vehicle; null once it is gone.</summary>
    public GameObject? GameObject => Core != null ? Core.gameObject : Vehicle != null ? Vehicle.gameObject : null;

    /// <summary>
    ///     Where the unit is: the object of its <see cref="Unit" />'s <see cref="Unit._unitPosition" />, which a game unit
    ///     moves as and its core may not be on, else its core's object; or the vehicle's body, which moves apart from its root.
    /// </summary>
    public Vector2 Position
    {
        get
        {
            if (Core == null)
                return Vehicle != null ? Vehicle.Position : Vector2.zero;
            var unit = Core.GetComponentInParent<Unit>();
            return unit != null && unit._unitPosition != null ? unit._unitPosition.transform.position : Core.transform.position;
        }
    }

    /// <summary>The unit of <paramref name="core" />.</summary>
    public static EnemyUnit Of(CoreComponent core) => new(core, null, core.GetInstanceID());

    /// <summary>The unit of <paramref name="vehicle" />.</summary>
    public static EnemyUnit Of(AiVehicle vehicle) => new(null, vehicle, vehicle.GetInstanceID());

    /// <summary>
    ///     Destroys the unit through the game's own death flow: a core's essential components, or a vehicle's pooled health,
    ///     for testing.
    /// </summary>
    public void Kill()
    {
        if (Core != null)
            foreach (var component in Core._essentialComponents.Where(c => c != null && !c.IsDestroyed))
                component.DestroyComponent();
        else if (Vehicle != null)
            Vehicle.Health.ApplyDamage(Vehicle.Health._currentHealth + 1f);
    }
}
