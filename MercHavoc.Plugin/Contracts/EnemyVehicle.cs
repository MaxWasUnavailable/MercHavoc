using System.Collections.Generic;
using MercHavoc.Core.Variants;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The registration of an enemy-side AI vehicle by <see cref="EnemyVehicles" />, on the vehicle's root.</summary>
internal sealed class EnemyVehicle : MonoBehaviour
{
    /// <summary>The name the vehicle's kill is shown by.</summary>
    public string Name { get; set; } = "";

    /// <summary>The variant the vehicle was built from, or null.</summary>
    public Variant? Variant { get; set; }

    /// <summary>The vehicle's radar marker object, or null without one.</summary>
    public GameObject? Marker { get; set; }

    /// <summary>The vehicle's elimination score.</summary>
    public EliminationScoringHandler? Scoring { get; set; }

    /// <summary>The vehicle's lights that were on when it spawned.</summary>
    public IReadOnlyList<Behaviour> Lights { get; set; } = [];
}
