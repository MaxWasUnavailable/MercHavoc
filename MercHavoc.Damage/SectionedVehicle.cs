using System;
using System.Collections.Generic;
using System.Linq;
using ManagerData;
using MercHavoc.Damage.Core;
using UnityEngine;

namespace MercHavoc.Damage;

/// <summary>A vehicle with weapon sections, on the object <see cref="SectionDamage.Attach" /> was given.</summary>
public sealed class SectionedVehicle : MonoBehaviour
{
    private readonly List<WeaponSection> _sections = [];

    /// <summary>Who drives the vehicle.</summary>
    public VehicleRole Role { get; private set; }

    /// <summary>The game's identifier of the vehicle's chassis.</summary>
    public string Chassis { get; private set; } = "";

    /// <summary>The loadout the vehicle was spawned with.</summary>
    public PlayerLoadoutData Loadout { get; private set; } = null!;

    /// <summary>The vehicle's pooled health, which every hit on it reaches.</summary>
    public HealthHandler Pooled { get; private set; } = null!;

    /// <summary>The vehicle's sections.</summary>
    public IReadOnlyList<WeaponSection> Sections => _sections;

    internal void Initialize(VehicleRole role, string chassis, PlayerLoadoutData loadout, HealthHandler pooled)
    {
        Role = role;
        Chassis = chassis;
        Loadout = loadout;
        Pooled = pooled;
    }

    /// <summary>The condition of every section; readable after the vehicle is gone.</summary>
    public IReadOnlyList<SectionState> Snapshot() => _sections.Select(section => section.State).ToList();

    /// <summary>The section named <paramref name="name" /> (case-insensitive), or null.</summary>
    public WeaponSection? Find(string name) => _sections.FirstOrDefault(s => s.SectionName.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds an intact section on <paramref name="root" /> with the given shares of the loadout's maximum health and armor.</summary>
    public WeaponSection AddSection(string name, Transform root, double structureShare, double armorShare)
    {
        var definition = new SectionDefinition(name, SectionDamage.PathOf(root, transform), structureShare, armorShare);
        var plan = SectionPlan.Build([definition], Helper.ModifierHelperClass.CalculateMaxHealth(Loadout), Helper.ModifierHelperClass.CalculateMaxArmor(Loadout), []);
        return Add(plan.Sections[0], root);
    }

    internal WeaponSection Add(PlannedSection planned, Transform root)
    {
        var section = WeaponSection.Attach(this, planned, root);
        _sections.Add(section);
        return section;
    }

    /// <summary>Each section's name and condition, for logs and <c>dump-state</c>.</summary>
    public string Describe() => string.Join("; ", _sections.Select(s => s.Summary()));
}
