using System.Collections.Generic;
using System.Linq;
using FunkyCode;
using UnityEngine;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     A unit hidden while its drop pod comes down: its renderers and lights are switched off, apart from the objects
///     it carries for the game (the camera and pointer targets), and switched back on when it is out. The game switches
///     some on while the unit is set up (the weapons' aim lines), so <see cref="Hold" /> switches off again whatever
///     came on since. The unit stays where it is, with its physics and health, so the game keeps placing it there.
/// </summary>
internal sealed class PodCargo
{
    private readonly GameObject _unit;
    private readonly IReadOnlyCollection<Transform> _carried;
    private readonly HashSet<Renderer> _renderers = [];
    private readonly HashSet<Behaviour> _lights = [];

    public PodCargo(GameObject unit, IReadOnlyCollection<Transform> carried)
    {
        _unit = unit;
        _carried = carried;
        Size = SpriteSize(unit, carried);
        Hold();
    }

    /// <summary>The unit's larger side as its sprites cover it, before it was hidden.</summary>
    public float Size { get; }

    /// <summary>Switches off the unit's renderers and lights that are on, to be switched on again by <see cref="Reveal" />.</summary>
    public void Hold()
    {
        if (_unit == null)
            return;
        foreach (var renderer in _unit.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !IsCarried(r)))
        {
            renderer.enabled = false;
            _renderers.Add(renderer);
        }

        foreach (var light in _unit.GetComponentsInChildren<Light2D>(true).Cast<Behaviour>()
                     .Concat(_unit.GetComponentsInChildren<LightSprite2D>(true))
                     .Where(l => l.enabled && !IsCarried(l)))
        {
            light.enabled = false;
            _lights.Add(light);
        }
    }

    /// <summary>Shows the unit again.</summary>
    public void Reveal()
    {
        foreach (var renderer in _renderers.Where(r => r != null))
            renderer.enabled = true;
        foreach (var light in _lights.Where(l => l != null))
            light.enabled = true;
    }

    private bool IsCarried(Component component) => IsCarried(component, _carried);

    private static bool IsCarried(Component component, IReadOnlyCollection<Transform> carried) =>
        carried.Any(c => c != null && component.transform.IsChildOf(c));

    private static float SpriteSize(GameObject unit, IReadOnlyCollection<Transform> carried)
    {
        var sprites = unit.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.enabled && r.sprite != null && !IsCarried(r, carried))
            .ToList();
        if (sprites.Count == 0)
            return 0f;
        var bounds = sprites[0].bounds;
        foreach (var sprite in sprites.Skip(1))
            bounds.Encapsulate(sprite.bounds);
        return Mathf.Max(bounds.size.x, bounds.size.y);
    }
}
