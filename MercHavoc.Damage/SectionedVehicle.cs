using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using Helper;
using ManagerData;
using MercHavoc.Common.Units;
using MercHavoc.Damage.Core;
using UnityEngine;

namespace MercHavoc.Damage;

/// <summary>
///     A vehicle with weapon sections, on the object <see cref="SectionDamage.Attach" /> was given. If some of its
///     sections share hull hits, every hit on its hull hit handlers strikes at most one of them, each with its share
///     (<see cref="HullHitShares" />), at the part of the hit's damage that passes the pooled shield.
/// </summary>
public sealed class SectionedVehicle : MonoBehaviour
{
    private static readonly System.Random Rolls = new();

    private readonly List<WeaponSection> _sections = [];
    private readonly List<WeaponSection> _hullShared = [];
    private readonly List<double> _hullShares = [];
    private bool _hullHooked;

    /// <summary>Who drives the vehicle.</summary>
    public VehicleRole Role { get; private set; }

    /// <summary>The game's identifier of the vehicle's chassis.</summary>
    public string Chassis { get; private set; } = "";

    /// <summary>The loadout the vehicle was spawned with.</summary>
    public PlayerLoadoutData Loadout { get; private set; } = null!;

    /// <summary>
    ///     The vehicle's pooled health: every hull hit reaches it, and of each section hit what its shield stops and the
    ///     pass-through share of the rest.
    /// </summary>
    public HealthHandler Pooled { get; private set; } = null!;

    /// <summary>The vehicle's sections.</summary>
    public IReadOnlyList<WeaponSection> Sections => _sections;

    /// <summary>The hull's hit handlers, which take every hit not on a section's hitbox; set by <see cref="Initialize" />.</summary>
    public IReadOnlyList<HitHandler> Hull { get; private set; } = [];

    /// <summary>The layer of the hull's hitboxes, the unit layer of the vehicle's side, which section hitboxes take too.</summary>
    public int HitboxLayer => Hull.Count > 0 ? Hull[0].gameObject.layer : UnitSides.PlayerLayer;

    /// <summary>The number of hits on the hull since a section began sharing them.</summary>
    public int HullHitCount { get; private set; }

    internal void Initialize(VehicleRole role, string chassis, PlayerLoadoutData loadout, HealthHandler pooled, IReadOnlyList<HitHandler> hull)
    {
        Role = role;
        Chassis = chassis;
        Loadout = loadout;
        Pooled = pooled;
        Hull = hull;
    }

    /// <summary>The vehicle's pooled shield as a hit of <paramref name="type" /> meets it.</summary>
    internal PooledShield Shield(DamageType type) =>
        Pooled == null || Pooled._maxShield <= 0 ? default : new PooledShield(Pooled._currentShield, DamageHelperClass.GetShieldDamageModifier(type));

    /// <summary>
    ///     Applies a hull hit to the sections that share hull hits: it strikes at most one of them, by their shares, with
    ///     the part of the hit that passes the pooled shield. Called for every hull hit that reaches the pooled health,
    ///     at the damage the hull handler applies, before the pooled health takes it.
    /// </summary>
    private void ShareHullHit(float damage, DamageType type)
    {
        HullHitCount++;
        var struck = HullHitShares.Struck(_hullShares, Rolls.NextDouble());
        if (struck != HullHitShares.None)
            _hullShared[struck].TakeHullHit((float)Shield(type).Passed(damage), type);
    }

    // Hooks the hull hit handlers once, when the first section that shares hull hits is added, so other vehicles keep no listener.
    private void ShareHull(WeaponSection section)
    {
        _hullShared.Add(section);
        _hullShares.Add(section.HullShare);
        if (_hullHooked)
            return;
        _hullHooked = true;
        foreach (var hull in Hull)
            hull.OnDamagedType.AddListener((damage, _, type) => ShareHullHit(damage, type));
    }

    /// <summary>The condition of every section; readable after the vehicle is gone.</summary>
    public IReadOnlyList<SectionState> Snapshot() => _sections.Select(section => section.State).ToList();

    /// <summary>The section named <paramref name="name" /> (case-insensitive), or null.</summary>
    public WeaponSection? Find(string name) => _sections.FirstOrDefault(s => s.SectionName.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Adds an intact section on <paramref name="root" /> with the given shares of the loadout's maximum health and
    ///     armor, and with a <paramref name="hullShare" /> above 0, that share of the hull's hits instead of a hitbox.
    /// </summary>
    public WeaponSection AddSection(string name, Transform root, double structureShare, double armorShare, double hullShare = 0)
    {
        var definition = new SectionDefinition(name, SectionDamage.PathOf(root, transform), structureShare, armorShare, hullShare, SectionMaps.Map.PassThrough);
        var plan = SectionPlan.Build([definition], Helper.ModifierHelperClass.CalculateMaxHealth(Loadout), Helper.ModifierHelperClass.CalculateMaxArmor(Loadout), []);
        return Add(plan.Sections[0], root);
    }

    internal WeaponSection Add(PlannedSection planned, Transform root)
    {
        var section = WeaponSection.Attach(this, planned, root);
        _sections.Add(section);
        if (planned.Definition.SharesHullHits)
            ShareHull(section);
        return section;
    }

    /// <summary>Each section's name and condition, for logs and <c>dump-state</c>.</summary>
    public string Describe() => string.Join("; ", _sections.Select(s => s.Summary()));
}
