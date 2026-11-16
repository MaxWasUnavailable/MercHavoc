using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using Modding;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Damage;

/// <summary>
///     A weapon-carrying section of a vehicle, laid out like the game's ablative armour plates: a
///     <see cref="UnitComponent" /> on the section object and a child hitbox on the player-side layer, shaped from the
///     section's sprites, whose <see cref="HitHandler" /> damages the vehicle's pooled health and forwards each hit to
///     the section. When the section is destroyed its weapons go offline, its hitbox is disabled so later hits land on
///     the hull, its sprites darken, and on the player's vehicle the HUD rows of its mounts are marked destroyed.
/// </summary>
public sealed class WeaponSection : MonoBehaviour
{
    private const int PlayerSideLayer = 6;
    private static readonly Color DestroyedTint = new(0.3f, 0.3f, 0.3f, 1f);

    private bool _restoring;

    /// <summary>The vehicle the section belongs to.</summary>
    public SectionedVehicle Vehicle { get; private set; } = null!;

    /// <summary>The section's name.</summary>
    public string SectionName { get; private set; } = "";

    /// <summary>The section's root transform; the weapon mounts below it go down with the section.</summary>
    public Transform Root { get; private set; } = null!;

    /// <summary>The game component that holds the section's armor and structure.</summary>
    public UnitComponent Unit { get; private set; } = null!;

    /// <summary>The hit handler of the section's hitbox.</summary>
    public HitHandler Hits { get; private set; } = null!;

    /// <summary>The section's hitbox.</summary>
    public Collider2D Hitbox { get; private set; } = null!;

    /// <summary>The weapon spawners below the root.</summary>
    public IReadOnlyList<P_WeaponSpawner> Mounts { get; private set; } = [];

    /// <summary>The ids of the weapon mounts the section carries.</summary>
    public IEnumerable<int> MountIds => Mounts.Select(m => m._weaponMountId).Distinct().OrderBy(id => id);

    /// <summary>The section's condition, kept current as it takes damage.</summary>
    public SectionState State { get; private set; } = null!;

    /// <summary>The number of hits the section's hitbox took.</summary>
    public int HitCount { get; private set; }

    internal static WeaponSection Attach(SectionedVehicle vehicle, PlannedSection planned, Transform root)
    {
        var mounts = root.GetComponentsInChildren<P_WeaponSpawner>().ToList();
        var sectionObject = new GameObject($"MercSection {planned.Definition.Name}");
        sectionObject.SetActive(false);
        sectionObject.transform.SetParent(root, false);

        // Maxima are set while inactive: UnitComponent.Awake copies them into the current values.
        var unit = sectionObject.AddComponent<UnitComponent>();
        unit._structureHealth = (float)planned.MaxStructure;
        unit._armorValue = (float)planned.MaxArmor;

        // The hit handler sits on a child: on the UnitComponent's own object, HitHandler.Awake would route hits to it alone.
        var hitboxObject = new GameObject("Hitbox") { layer = PlayerSideLayer };
        hitboxObject.transform.SetParent(sectionObject.transform, false);
        var hitbox = ShapeHitbox(hitboxObject, root, mounts);
        var hits = hitboxObject.AddComponent<HitHandler>();
        hits._canTakeCollisionDamage = false;
        hits._healthHandler = vehicle.Pooled;

        var section = sectionObject.AddComponent<WeaponSection>();
        section.Vehicle = vehicle;
        section.SectionName = planned.Definition.Name;
        section.Root = root;
        section.Unit = unit;
        section.Hits = hits;
        section.Hitbox = hitbox;
        section.Mounts = mounts;
        hits.OnHit.AddListener(() => section.HitCount++);
        hits.OnDamagedType.AddListener((damage, _, type) => section.TakeHit(damage, type));
        unit.OnStructureDestroyed.AddListener(section.GoOffline);
        sectionObject.SetActive(true);

        section.Restore(planned);
        return section;
    }

    private void Restore(PlannedSection planned)
    {
        Unit._currentStructureHealth = (float)planned.Structure;
        Unit._currentArmorValue = (float)planned.Armor;
        State = SectionState.Of(SectionName, planned.Structure, planned.MaxStructure, planned.Armor, planned.MaxArmor, planned.Items);
        if (!planned.Destroyed)
            return;

        _restoring = true;
        Unit.DestroyComponent();
        _restoring = false;
    }

    /// <summary>Damages the section alone, as a hit on its hitbox does besides damaging the pooled health.</summary>
    internal void TakeHit(float damage, DamageType type)
    {
        if (Unit.IsDestroyed)
            return;
        Unit.DamageComponent(damage, type);
        if (!Unit.IsDestroyed)
            RefreshState(State.Items);
        SectionDamage.Logger.Debug($"Section '{SectionName}' hit for {damage:0.##} {type}: {Summary()}");
        SectionDamage.RaiseDamaged(Vehicle, this);
    }

    private void GoOffline()
    {
        var weapons = Mounts.SelectMany(m => Enumerable.Range(0, m.transform.childCount).Select(i => m.transform.GetChild(i).gameObject)).ToList();
        foreach (var weapon in weapons)
            weapon.SetActive(false);
        foreach (var sprite in Root.GetComponentsInChildren<SpriteRenderer>())
            sprite.color = DestroyedTint;
        Hitbox.enabled = false;
        var rows = Vehicle.Role == VehicleRole.Player ? WeaponRows.MarkDestroyed(MountIds.ToList()) : 0;

        RefreshState(_restoring ? State.Items : CarriedItems());
        SectionDamage.Logger.Info($"Section '{SectionName}' {(_restoring ? "restored as destroyed" : "destroyed")}: " +
                                  $"{weapons.Count} weapon object(s) offline on mount(s) {string.Join(",", MountIds)}, {rows} HUD row(s) marked, " +
                                  $"items [{string.Join(", ", State.Items)}]");
        if (!_restoring)
            SectionDamage.RaiseDestroyed(Vehicle, this);
    }

    // The game identifiers of the weapons fitted on the section's mounts.
    private List<string> CarriedItems()
    {
        var weapons = Vehicle.Loadout.SelectedWeaponItems;
        return MountIds.Where(id => id >= 0 && id < weapons.Length && weapons[id] != null).Select(id => weapons[id].UnlockGuid).ToList();
    }

    private void RefreshState(IReadOnlyList<string> items) =>
        State = SectionState.Of(SectionName, Unit._currentStructureHealth, Unit._structureHealth, Unit._currentArmorValue, Unit._armorValue, items);

    private static Collider2D ShapeHitbox(GameObject hitboxObject, Transform root, IReadOnlyCollection<P_WeaponSpawner> mounts)
    {
        var weaponRoots = mounts.Select(m => m.transform).ToList();
        var renderers = root.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => !weaponRoots.Any(w => r.transform.IsChildOf(w)))
            .ToList();

        var polygon = hitboxObject.AddComponent<PolygonCollider2D>();
        ModHelper.SetPolygonFromSpritePhysicsShapes(polygon, renderers);
        if (polygon.pathCount > 0)
            return polygon;

        DestroyImmediate(polygon);
        var box = hitboxObject.AddComponent<BoxCollider2D>();
        var corners = renderers.Where(r => r.sprite != null).SelectMany(r =>
        {
            var bounds = r.sprite.bounds;
            return new[]
            {
                new Vector3(bounds.min.x, bounds.min.y), new Vector3(bounds.min.x, bounds.max.y),
                new Vector3(bounds.max.x, bounds.min.y), new Vector3(bounds.max.x, bounds.max.y)
            }.Select(c => (Vector2)hitboxObject.transform.InverseTransformPoint(r.transform.TransformPoint(c)));
        }).ToList();
        if (corners.Count == 0)
            return box;

        var min = new Vector2(corners.Min(c => c.x), corners.Min(c => c.y));
        var max = new Vector2(corners.Max(c => c.x), corners.Max(c => c.y));
        box.offset = (min + max) / 2f;
        box.size = max - min;
        return box;
    }

    /// <summary>The section's name and condition.</summary>
    public string Summary() =>
        $"{SectionName} {(State.Destroyed ? "destroyed" : PaperDoll.Percent(State.Structure))} " +
        $"(structure {Unit._currentStructureHealth:0.#}/{Unit._structureHealth:0.#}, armor {Unit._currentArmorValue:0.#}/{Unit._armorValue:0.#})";

    /// <summary>Everything about the section, for the debug channel.</summary>
    public string Describe()
    {
        var shape = Hitbox is PolygonCollider2D p ? $"polygon {p.pathCount} path(s)" : $"box {((BoxCollider2D)Hitbox).size}";
        return $"{Summary()}, hits {HitCount}, mounts [{string.Join(",", MountIds)}], " +
               $"weapons active {Mounts.Sum(m => m.GetComponentsInChildren<PlayerWeaponHandler>().Length)}, items [{string.Join(", ", State.Items)}], " +
               $"hitbox {shape} at {Hitbox.bounds.center} enabled {Hitbox.enabled}, root {Root.name}";
    }
}
