using System;
using System.Collections.Generic;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Units;

/// <summary>
///     What a vehicle's top speed comes from: its move controller's engine force and its body's linear damping. Top speed
///     is computed as the game's vehicle builder does (<c>VehiclePropertyListSetter.CalculateVehicleSpeed</c>), in float.
/// </summary>
/// <param name="EngineForce">The move controller's engine force (a walker's engine force, a tank's or wheeled vehicle's acceleration).</param>
/// <param name="Damping">The body's linear damping.</param>
public readonly record struct Drive(float EngineForce, float Damping)
{
    /// <summary>This drive with its engine force scaled by the speed traits among <paramref name="traits" />, as a spawned unit's is.</summary>
    public Drive With(IEnumerable<Trait> traits) => this with { EngineForce = EngineForce * (float)TraitRules.Factor(traits, TraitEffectKind.Speed) };

    /// <summary>The top speed in km/h at <paramref name="weight" />, rounded to a tenth: engine force over weight times damping; 0 without weight or damping.</summary>
    public float TopSpeed(float weight) => weight <= 0f || Damping <= 0f ? 0f : (float)Math.Round(EngineForce / (weight * Damping) * 3.6f, 1);

    /// <summary>
    ///     The change in top speed that a loadout's weight makes, the builder's speed modifier: the top speed at
    ///     <paramref name="loaded" /> weight less the one at the <paramref name="empty" /> vehicle's, rounded to a tenth.
    /// </summary>
    public float WeightChange(float loaded, float empty) => (float)Math.Round(TopSpeed(loaded) - TopSpeed(empty), 1);
}
