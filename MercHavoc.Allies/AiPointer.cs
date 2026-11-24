using System.Collections.Generic;
using System.Linq;
using Combat;
using ManagerData;
using MercHavoc.Common.Items;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     The point an AI vehicle's weapons take for the pointer: a <see cref="GameData" /> of its own, in place of the game's
///     with the player's pointer, on its weapons (which set their shells off at the pointer's distance) and on the
///     projectiles they spawn (missiles that steer to the pointer). A prefab that refers to the game's is replaced by a clone
///     kept under an inactive object. Once <see cref="Destroy" /> is called, missiles still in flight fly straight on.
/// </summary>
[Feature(AiVehicles.FeatureName)]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.EnableDynamicRange))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._gameData))]
[RequiresMember(typeof(PointerMissileGuidance), nameof(PointerMissileGuidance._gameData))]
[RequiresMember(typeof(MissileGuidance), nameof(MissileGuidance._gameData))]
[RequiresMember(typeof(MissileGuidance), nameof(MissileGuidance._guidance))]
[RequiresMember(typeof(GameData), nameof(GameData.PointerPosition))]
internal sealed class AiPointer
{
    private readonly GameData _data = ScriptableObject.CreateInstance<GameData>();
    private readonly Dictionary<GameObject, GameObject?> _clones = new();
    private readonly GameObject _templates;

    /// <summary>A pointer whose prefab clones go under a new inactive object named <paramref name="templatesName" />.</summary>
    public AiPointer(string templatesName)
    {
        _templates = new GameObject(templatesName);
        _templates.SetActive(false);
    }

    /// <summary>The inactive object holding the prefab clones.</summary>
    public Transform Templates => _templates.transform;

    /// <summary>Moves the pointer to <paramref name="position" />.</summary>
    public void MoveTo(Vector2 position) => _data.PointerPosition = position;

    /// <summary>Puts the pointer in place of the game's on everything below <paramref name="root" /> and the prefabs it refers to.</summary>
    public void Attach(GameObject root)
    {
        foreach (var weapon in root.GetComponentsInChildren<ProjectileWeaponHandler>(true).Where(UsesPointer))
            weapon._gameData = _data;
        foreach (var missile in root.GetComponentsInChildren<PointerMissileGuidance>(true).Where(UsesPointer))
            missile._gameData = _data;
        foreach (var missile in root.GetComponentsInChildren<MissileGuidance>(true).Where(UsesPointer))
            missile._gameData = _data;
        PrefabReferences.Replace(root, Own);
    }

    /// <summary>Destroys the pointer and its prefab clones.</summary>
    public void Destroy()
    {
        Object.Destroy(_data);
        Object.Destroy(_templates);
    }

    // The pointer's clone of a prefab that uses the game's pointer, or leads to one that does; null for any other.
    private GameObject? Own(GameObject prefab)
    {
        if (_clones.TryGetValue(prefab, out var known))
            return known;
        if (!PrefabReferences.Reachable(prefab).Any(UsesPointer))
            return _clones[prefab] = null;

        var clone = Object.Instantiate(prefab, _templates.transform);
        clone.name = prefab.name;
        _clones[prefab] = clone;
        Attach(clone);
        return clone;
    }

    private static bool UsesPointer(GameObject prefab) =>
        prefab.GetComponentsInChildren<ProjectileWeaponHandler>(true).Any(UsesPointer) ||
        prefab.GetComponentsInChildren<PointerMissileGuidance>(true).Any(UsesPointer) ||
        prefab.GetComponentsInChildren<MissileGuidance>(true).Any(UsesPointer);

    private static bool UsesPointer(ProjectileWeaponHandler weapon) => weapon.EnableDynamicRange && weapon._gameData != null;

    private static bool UsesPointer(PointerMissileGuidance missile) => missile._gameData != null;

    private static bool UsesPointer(MissileGuidance missile) =>
        missile._guidance == MissileGuidance.GuidanceTypes.Pointer && missile._gameData != null;
}
