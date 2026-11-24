using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     A site gun's root. While it is cold, every script of the gun is off, so it sees, turns, fires and shows nothing, and
///     so are its colliders on the sides' layers, which the detectors, weapons and explosions of both sides find units by,
///     and the glow of its sprites; its body still blocks the way. Switched on, it is a unit that has just spawned.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class SiteGun : MonoBehaviour
{
    // How the game's units name their glowing sprites.
    private const string Glow = "EnergySprite";

    private List<Behaviour> _cold = [];
    private List<SpriteRenderer> _dark = [];

    /// <summary>The objective the gun is switched on with.</summary>
    public string Objective { get; private set; } = "";

    /// <summary>True once the gun is switched on.</summary>
    public bool IsOn { get; private set; }

    /// <summary>Makes the gun a cold one of <paramref name="objective" />, before its components wake, and holds it on its spot.</summary>
    public void Cool(string objective)
    {
        Objective = objective;
        foreach (var body in GetComponentsInChildren<Rigidbody2D>(true))
            body.constraints |= RigidbodyConstraints2D.FreezePosition;
        _cold = GetComponentsInChildren<MonoBehaviour>(true).Where(part => part != null && part != this).Cast<Behaviour>()
            .Concat(GetComponentsInChildren<Collider2D>(true).Where(c => UnitSides.OfLayer(c.gameObject.layer) != null))
            .Where(part => part.enabled)
            .ToList();
        _dark = GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.enabled && s.name.EndsWith(Glow, StringComparison.Ordinal)).ToList();
        foreach (var part in _cold)
            part.enabled = false;
        foreach (var sprite in _dark)
            sprite.enabled = false;
    }

    /// <summary>Switches the gun on.</summary>
    public void SwitchOn()
    {
        IsOn = true;
        foreach (var part in _cold.Where(part => part != null))
            part.enabled = true;
        foreach (var sprite in _dark.Where(sprite => sprite != null))
            sprite.enabled = true;
        _cold = [];
        _dark = [];
    }
}
