using System.Collections.Generic;
using System.Linq;
using AI.Units;
using Combat;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Contracts;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>What fires in a lane of the gunnery bench; it stands on its spot and outlasts what is fired back at it.</summary>
internal interface IBenchShooter
{
    /// <summary>False once it is gone, as with its scene.</summary>
    bool IsThere { get; }

    /// <summary>The shots it has fired.</summary>
    int Shots { get; }

    /// <summary>The damage it has taken.</summary>
    float Lost { get; }

    /// <summary>Has it fire no more.</summary>
    void CeaseFire();

    /// <summary>Takes it out of the scene.</summary>
    void Remove();
}

/// <summary>A kind of shooter the gunnery bench can field.</summary>
internal interface IBenchShooterKind
{
    /// <summary>What the report calls it.</summary>
    string Name { get; }

    /// <summary>Puts one of its kind at <paramref name="at" />, with <paramref name="gunnery" /> if it takes one, facing up.</summary>
    IBenchShooter Spawn(Vector2 at, GunnerySkill? gunnery);
}

/// <summary>Enemy-side vehicles of a variant, on Hold.</summary>
internal sealed class VariantShooters(Variant variant) : IBenchShooterKind
{
    private const double DamageFactor = 0.14;
    private const double FightingDistance = 60;

    public string Name => variant.Id;

    public IBenchShooter Spawn(Vector2 at, GunnerySkill? gunnery)
    {
        var vehicle = EnemyVehicles.Spawn(variant, at, DamageFactor, FightingDistance);
        vehicle.Command(AiOrder.Hold);
        vehicle.Gunnery = gunnery;
        GunneryBench.Toughen(vehicle);
        return new Shooter(vehicle);
    }

    private sealed class Shooter(AiVehicle vehicle) : IBenchShooter
    {
        public bool IsThere => vehicle != null;
        public int Shots => vehicle.Shots;
        public float Lost => GunneryBench.Lost(vehicle);
        public void CeaseFire() => vehicle.HoldsFire = true;
        public void Remove() => Object.Destroy(vehicle.gameObject);
    }
}

/// <summary>Copies of a loaded HIVE unit group, kept on their spot, which aim and fire as the game has them.</summary>
[RequiresMember(typeof(UnitDetector), nameof(UnitDetector._detectionRadius))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._structureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentStructureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._armorValue))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentArmorValue))]
internal sealed class HiveShooters : IBenchShooterKind
{
    private const float Structure = 100000f;
    private const float Sight = 75f;

    private readonly GameObject _prefab;

    /// <summary>Shooters of the group whose asset is called <paramref name="group" />.</summary>
    /// <exception cref="CommandException">No such group is loaded.</exception>
    public HiveShooters(string group)
    {
        Name = group;
        _prefab = ForceDirector.LoadedGroups().TryGetValue(group, out var data) && data.Prefab != null
            ? data.Prefab
            : throw new CommandException($"No unit group '{group}' is loaded");
    }

    public string Name { get; }

    public IBenchShooter Spawn(Vector2 at, GunnerySkill? gunnery)
    {
        var holder = new GameObject("MercHavoc gunnery bench holder");
        holder.SetActive(false);
        var unit = Object.Instantiate(_prefab, at, Quaternion.Euler(0f, 0f, 90f), holder.transform);
        // Its parts copy their structure as they wake.
        foreach (var part in unit.GetComponentsInChildren<UnitComponent>(true))
            part._structureHealth = Structure;
        foreach (var detector in unit.GetComponentsInChildren<UnitDetector>(true))
            detector._detectionRadius = Mathf.Max(detector._detectionRadius, Sight);
        var piece = unit.AddComponent<SiteArtilleryPiece>();
        piece.Place(at);
        foreach (var weapon in unit.GetComponentsInChildren<UnitWeaponHandler>(true))
            SiteArtilleryPieces.CountShots(weapon, piece);
        unit.transform.SetParent(null, true);
        Object.Destroy(holder);
        return new Shooter(piece);
    }

    private sealed class Shooter(SiteArtilleryPiece piece) : IBenchShooter
    {
        private readonly List<UnitComponent> _parts = piece.GetComponentsInChildren<UnitComponent>(true).ToList();

        public bool IsThere => piece != null;
        public int Shots => piece.Shots;
        public float Lost => _parts.Where(part => part != null).Sum(part => part._structureHealth - part._currentStructureHealth + part._armorValue - part._currentArmorValue);

        public void CeaseFire()
        {
            foreach (var weapon in piece.GetComponentsInChildren<UnitWeaponHandler>(true))
                weapon.IsActive = false;
        }

        public void Remove() => Object.Destroy(piece.gameObject);
    }
}
