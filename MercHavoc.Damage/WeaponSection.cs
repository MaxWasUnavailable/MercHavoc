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
///     <see cref="UnitComponent" /> on the section object and a child hitbox on the hull's layer, shaped from the
///     section's sprites, whose <see cref="HitHandler" /> is on the vehicle's pooled health; each hit on it is split
///     (<see cref="SectionHitSplit" />): the pooled shield takes it first, and of what passes the shield the section takes
///     all but its <see cref="PassThrough" /> share, which the pooled health takes. A section inside the hull outline
///     (<see cref="HullShare" /> above 0) has no hitbox; it takes its share of the hull's hits through
///     <see cref="SectionedVehicle" />. When the section is destroyed its weapons go offline, its hitbox is disabled so
///     later hits land on the hull, its sprites darken, and on the player's vehicle the HUD rows of its mounts are marked
///     destroyed.
/// </summary>
public sealed class WeaponSection : MonoBehaviour
{
    private static readonly Color DestroyedTint = new(0.3f, 0.3f, 0.3f, 1f);
    private static readonly Dictionary<HitHandler, WeaponSection> ByHitbox = new();

    private bool _restoring;
    private bool _hitting;

    // The structure the section's state was last taken at.
    private float _stateStructure;

    /// <summary>The vehicle the section belongs to.</summary>
    public SectionedVehicle Vehicle { get; private set; } = null!;

    /// <summary>The section's name.</summary>
    public string SectionName { get; private set; } = "";

    /// <summary>The section's root transform; the weapon mounts below it go down with the section.</summary>
    public Transform Root { get; private set; } = null!;

    /// <summary>The game component that holds the section's armor and structure.</summary>
    public UnitComponent Unit { get; private set; } = null!;

    /// <summary>The hit handler of the section's hitbox; null for a section that shares hull hits.</summary>
    public HitHandler? Hits { get; private set; }

    /// <summary>The section's hitbox; null for a section that shares hull hits.</summary>
    public Collider2D? Hitbox { get; private set; }

    /// <summary>The share of the vehicle's hull hits that strike the section; 0 for a section with its own hitbox.</summary>
    public double HullShare { get; private set; }

    /// <summary>The share of each hit on the section's hitbox, of what passes the pooled shield, that reaches the vehicle's pooled health.</summary>
    public double PassThrough { get; private set; }

    /// <summary>The weapon spawners below the root.</summary>
    public IReadOnlyList<P_WeaponSpawner> Mounts { get; private set; } = [];

    /// <summary>The ids of the weapon mounts the section carries.</summary>
    public IEnumerable<int> MountIds => Mounts.Select(m => m._weaponMountId).Distinct().OrderBy(id => id);

    /// <summary>The section's condition, kept current as it takes damage.</summary>
    public SectionState State { get; private set; } = null!;

    /// <summary>The number of hits the section's hitbox took, or for a section that shares hull hits, the hull hits that struck it.</summary>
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

        var section = sectionObject.AddComponent<WeaponSection>();
        section.Vehicle = vehicle;
        section.SectionName = planned.Definition.Name;
        section.Root = root;
        section.Unit = unit;
        section.HullShare = planned.Definition.HullShare;
        section.PassThrough = planned.Definition.PassThrough;
        section.Mounts = mounts;
        if (!planned.Definition.SharesHullHits)
            section.AddHitbox(root, mounts);
        unit.OnStructureDestroyed.AddListener(section.GoOffline);
        sectionObject.SetActive(true);

        section.Restore(planned);
        return section;
    }

    private void AddHitbox(Transform root, IReadOnlyCollection<P_WeaponSpawner> mounts)
    {
        // The hit handler sits on a child: on the UnitComponent's own object, HitHandler.Awake would route hits to it alone.
        var hitboxObject = new GameObject("Hitbox") { layer = Vehicle.HitboxLayer };
        hitboxObject.transform.SetParent(transform, false);
        Hitbox = ShapeHitbox(hitboxObject, root, mounts);
        Hits = hitboxObject.AddComponent<HitHandler>();
        Hits._canTakeCollisionDamage = false;
        Hits._healthHandler = Vehicle.Pooled;
        Hits.OnHit.AddListener(() => HitCount++);
        ByHitbox[Hits] = this;
    }

    /// <summary>The section whose hitbox has the hit handler <paramref name="hits" />, or null.</summary>
    internal static WeaponSection? OfHitbox(HitHandler hits) => ByHitbox.TryGetValue(hits, out var section) ? section : null;

    /// <summary>
    ///     Applies the section's part of a hit of <paramref name="damage" /> on its hitbox and returns the part the pooled
    ///     health takes: what the pooled shield stops and the pass-through share of the rest, all of it once the section is
    ///     destroyed.
    /// </summary>
    internal float Absorb(float damage, DamageType type)
    {
        var split = SectionHitSplit.Of(damage, PassThrough, Unit.IsDestroyed, Vehicle.Shield(type));
        if (split.Section > 0)
            TakeHit((float)split.Section, type);
        return (float)split.Hull;
    }

    /// <summary>Applies the section's part of a hit of <paramref name="damage" /> that has passed the pooled shield, and nothing to the pooled health.</summary>
    internal void AbsorbPassed(float damage, DamageType type)
    {
        var split = SectionHitSplit.Of(damage, PassThrough, Unit.IsDestroyed);
        if (split.Section > 0)
            TakeHit((float)split.Section, type);
    }

    // A burning UnitComponent loses structure between hits; the state follows it.
    private void LateUpdate()
    {
        if (State is null || Unit == null || Unit.IsDestroyed || Unit._currentStructureHealth == _stateStructure)
            return;
        RefreshState(State.Items, State.Mounts);
        SectionDamage.RaiseDamaged(Vehicle, this);
    }

    // A reference check: the hit handler is destroyed along with the section, possibly before this runs.
    private void OnDestroy()
    {
        if (!ReferenceEquals(Hits, null))
            ByHitbox.Remove(Hits);
    }

    /// <summary>Damages the section with a hull hit that struck it, at the part of the hit that passed the pooled shield.</summary>
    internal void TakeHullHit(float damage, DamageType type)
    {
        HitCount++;
        if (damage > 0)
            TakeHit(damage, type);
    }

    private void Restore(PlannedSection planned)
    {
        Unit._currentStructureHealth = (float)planned.Structure;
        Unit._currentArmorValue = (float)planned.Armor;
        State = SectionState.Of(SectionName, planned.Structure, planned.MaxStructure, planned.Armor, planned.MaxArmor, planned.Items, planned.Mounts);
        _stateStructure = Unit._currentStructureHealth;
        if (!planned.Destroyed)
            return;

        _restoring = true;
        Unit.DestroyComponent();
        _restoring = false;
    }

    /// <summary>Damages the section alone.</summary>
    internal void TakeHit(float damage, DamageType type)
    {
        if (Unit.IsDestroyed)
            return;
        _hitting = true;
        try
        {
            Unit.DamageComponent(damage, type);
        }
        finally
        {
            _hitting = false;
        }

        if (!Unit.IsDestroyed)
            RefreshState(State.Items, State.Mounts);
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
        if (Hitbox != null)
            Hitbox.enabled = false;
        var rows = Vehicle.Role == VehicleRole.Player ? WeaponRows.MarkDestroyed(MountIds.ToList()) : 0;

        if (_restoring)
        {
            RefreshState(State.Items, State.Mounts);
        }
        else
        {
            var carried = CarriedItems();
            RefreshState(carried.Select(c => c.Item).ToList(), carried.Select(c => c.Mount).ToList());
        }

        SectionDamage.Logger.Info($"Section '{SectionName}' {(_restoring ? "restored as destroyed" : "destroyed")}: " +
                                  $"{weapons.Count} weapon object(s) offline on mount(s) {string.Join(",", MountIds)}, {rows} HUD row(s) marked, " +
                                  $"items [{CarriedText()}]");
        if (_restoring)
            return;
        SectionDamage.RaiseDestroyed(Vehicle, this);
        // A section burnt out has no hit to report its last state.
        if (!_hitting)
            SectionDamage.RaiseDamaged(Vehicle, this);
    }

    // The game identifiers of the weapons fitted on the section's mounts, with their mounts.
    private List<(int Mount, string Item)> CarriedItems()
    {
        var weapons = Vehicle.Loadout.SelectedWeaponItems;
        return MountIds.Where(id => id >= 0 && id < weapons.Length && weapons[id] != null).Select(id => (id, weapons[id].UnlockGuid)).ToList();
    }

    // The recorded items as "mount:item".
    private string CarriedText() => string.Join(", ", State.Items.Select((item, i) => $"{State.Mounts[i]}:{item}"));

    private void RefreshState(IReadOnlyList<string> items, IReadOnlyList<int> mounts)
    {
        State = SectionState.Of(SectionName, Unit._currentStructureHealth, Unit._structureHealth, Unit._currentArmorValue, Unit._armorValue, items, mounts);
        _stateStructure = Unit._currentStructureHealth;
    }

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
        $"{SectionName} {(State.Destroyed ? "destroyed" : Percentages.Whole(State.Structure))} " +
        $"(structure {Unit._currentStructureHealth:0.#}/{Unit._structureHealth:0.#}, armor {Unit._currentArmorValue:0.#}/{Unit._armorValue:0.#})";

    /// <summary>Everything about the section, for the debug channel.</summary>
    public string Describe()
    {
        string hits;
        if (Hitbox == null)
            hits = $"hull share {Percentages.Whole(HullShare)}, struck by {HitCount} of {Vehicle.HullHitCount} hull hit(s)";
        else
        {
            var shape = Hitbox is PolygonCollider2D p ? $"polygon {p.pathCount} path(s)" : $"box {((BoxCollider2D)Hitbox).size}";
            hits = $"hits {HitCount}, pass-through {Percentages.Whole(PassThrough)}, hitbox {shape} at {Hitbox.bounds.center} enabled {Hitbox.enabled}";
        }

        return $"{Summary()}, mounts [{string.Join(",", MountIds)}], " +
               $"weapons active {Mounts.Sum(m => m.GetComponentsInChildren<PlayerWeaponHandler>().Length)}, items [{CarriedText()}], " +
               $"{hits}, root {Root.name}";
    }
}
