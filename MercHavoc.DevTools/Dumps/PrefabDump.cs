using System;
using System.Collections.Generic;
using System.Linq;
using AI.Units;
using Newtonsoft.Json.Linq;
using Pathfinding;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.DevTools.Dumps;

/// <summary>
///     Describes a prefab's hierarchy depth-first, with the serialized settings of the components that matter for
///     damage, mounts and AI. References to other objects are written as hierarchy paths from the prefab root.
///     Particle system subtrees (visual effects) are left out of the node list unless the dump is full, which also
///     describes every other game component by its serialized fields (<see cref="SerializedFields" />).
/// </summary>
internal sealed class PrefabDump
{
    private readonly Dictionary<Transform, string> _paths = new();
    private readonly List<Transform> _nodes = [];
    private readonly bool _full;

    public PrefabDump(GameObject root, bool full = false)
    {
        Root = root;
        _full = full;
        Index(root.transform, root.name, false);
    }

    public GameObject Root { get; }

    /// <summary>Number of transforms left out of <see cref="Nodes" /> because they belong to a particle system.</summary>
    public int OmittedEffectNodes => _paths.Count - _nodes.Count;

    /// <summary>Components of type <typeparamref name="T" /> in the prefab, including inactive children.</summary>
    public IEnumerable<T> Components<T>() where T : Component => Root.GetComponentsInChildren<T>(true);

    public string PathOf(Component component) => PathOf(component.transform);

    public JArray Nodes() => DumpFile.ToArray(_nodes.Select(DescribeNode));

    public static float Round(float value) => (float)Math.Round(value, 3);

    private void Index(Transform transform, string path, bool inEffect)
    {
        inEffect |= !_full && transform.GetComponent<ParticleSystem>() != null;
        _paths.Add(transform, path);
        if (!inEffect)
            _nodes.Add(transform);

        var names = Enumerable.Range(0, transform.childCount).Select(i => transform.GetChild(i).name).ToList();
        for (var i = 0; i < transform.childCount; i++)
        {
            var child = transform.GetChild(i);
            var name = names.Count(n => n == child.name) > 1 ? $"{child.name}#{i}" : child.name;
            Index(child, $"{path}/{name}", inEffect);
        }
    }

    internal string PathOf(Transform transform) =>
        _paths.TryGetValue(transform, out var path) ? path : $"(outside prefab) {transform.name}";

    private string? Ref(Component? component) => component == null ? null : PathOf(component.transform);

    private string? Ref(GameObject? gameObject) => gameObject == null ? null : PathOf(gameObject.transform);

    private string[]? Refs<T>(IEnumerable<T>? components) where T : Component =>
        components?.Select(c => Ref(c) ?? "(none)").ToArray();

    private string[]? Refs(IEnumerable<GameObject>? gameObjects) =>
        gameObjects?.Select(go => Ref(go) ?? "(none)").ToArray();

    private object DescribeNode(Transform transform) => new
    {
        path = _paths[transform],
        active = transform.gameObject.activeSelf,
        layer = transform.gameObject.layer,
        components = transform.GetComponents<Component>().Where(c => c is not Transform).Select(DescribeComponent).ToArray()
    };

    private JObject DescribeComponent(Component? component)
    {
        if (component == null)
            return new JObject { ["type"] = "(missing script)" };

        var result = new JObject { ["type"] = component.GetType().Name };
        var enabled = component switch
        {
            Behaviour behaviour => behaviour.enabled,
            Renderer renderer => renderer.enabled,
            _ => (bool?)null
        };
        if (enabled == false)
            result["enabled"] = false;

        try
        {
            if (Details(component) is { } details)
                result.Merge(DumpFile.ToToken(details));
        }
        catch (Exception e)
        {
            result["error"] = e.Message;
        }

        return result;
    }

    private object? Details(Component component) => component switch
    {
        HitHandler h => new
        {
            unitComponent = Ref(h._unitComponent),
            healthHandler = Ref(h._healthHandler),
            secondaryHealthHandler = Ref(h._secondaryHealthHandler),
            pierceResistance = h._pojectilePierceResistance,
            projectileHealth = h._projectileHealth,
            canTakeCollisionDamage = h._canTakeCollisionDamage
        },
        HealthHandler h => new
        {
            maxHealth = h._maxHealth,
            maxArmor = h._maxArmor,
            maxShield = h._maxShield,
            deathDelay = h._deathDelay,
            deleteOnDeath = h._deleteOnDeath,
            parentObject = Ref(h._parentObject)
        },
        UnitComponent u => new
        {
            structure = u._structureHealth,
            armor = u._armorValue,
            pierceResistance = u._pojectilePierceResistance,
            internalComponents = Ref(u._internalComponentsHandler),
            connected = Refs(u._connectedComponents),
            attached = Refs(u._attachedComponents),
            disabledOnDestruction = Refs(u._destroyGameObjects)
        },
        CoreComponent c => new
        {
            coreName = c._coreName,
            essential = Refs(c._essentialComponents),
            essentialStructure = c._essentialComponents?.Where(e => e != null).Sum(e => e._structureHealth),
            disabledOnDeath = Refs(c._disableOnDeath),
            deathDelay = c._deathDelay
        },
        InternalComponentsHandler h => new
        {
            internalComponents = Refs(h._internalComponents),
            connectedHandlers = Refs(h._connectedComponentHandlers)
        },
        InternalComponent_WeaponMount m => new
        {
            name = m.ComponentName,
            state = m.State,
            canBeCrit = m.CanBeCrit,
            weapons = Refs(m._unitWeaponHandlers)
        },
        InternalComponent i => new { name = i.ComponentName, state = i.State, canBeCrit = i.CanBeCrit },
        UnitWeaponHandler w => new
        {
            firePoint = Ref(w._firePoint),
            fireDistance = w._fireDistance,
            minFireDistance = w._minFireDistance,
            reloadTime = w._reloadTime,
            maxAmmo = w._maxAmmo,
            fireDelay = w._fireDelay
        },
        EliminationScoringHandler e => new { score = e._scoreAmount, callOnDisable = e._callOnDisable },
        FollowerEntity f => new { maxSpeed = f.maxSpeed, rotationSpeed = f.rotationSpeed },
        P_WeaponSpawner s => new
        {
            weaponMountId = s._weaponMountId,
            weaponGroup = s._weaponGroup,
            flip = s._flipWeapon,
            sortingOrder = s._sortingOrder
        },
        P_ModuleMountSpawner s => new { groupId = s._groupId, slotId = s._slotId, sortingOrder = s._sortingOrder },
        P_SupportSpawner s => new { supportMountId = s._supportMountId, flip = s._flipSupport, sortingOrder = s._sortingOrder },
        Rigidbody2D r => new { bodyType = r.bodyType.ToString(), mass = r.mass },
        Collider2D c => DescribeCollider(c),
        SpriteRenderer r => new { sprite = r.sprite == null ? null : r.sprite.name, sortingLayer = r.sortingLayerName, r.sortingOrder },
        _ when _full => SerializedFields.Describe(component, this),
        _ => null
    };

    private static object DescribeCollider(Collider2D collider) => new
    {
        isTrigger = collider.isTrigger,
        offset = Vector(collider.offset),
        size = collider switch
        {
            BoxCollider2D box => Vector(box.size),
            CapsuleCollider2D capsule => Vector(capsule.size),
            _ => null
        },
        radius = collider is CircleCollider2D circle ? Round(circle.radius) : (float?)null,
        paths = collider is PolygonCollider2D polygon ? polygon.pathCount : (int?)null,
        points = collider switch
        {
            PolygonCollider2D shape => shape.GetTotalPointCount(),
            EdgeCollider2D edge => edge.pointCount,
            _ => (int?)null
        }
    };

    private static float[] Vector(Vector2 v) => [Round(v.x), Round(v.y)];
}
