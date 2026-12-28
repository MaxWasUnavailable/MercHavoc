using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using AI.Units;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.UI;
using Units.ComponentSystem;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a protect objective. Once the objective is active and the player's unit is in the scene (or after
///     <see cref="PlacedTarget.PlayerWait" /> seconds), it sets up its sites: built sites (<see cref="ProtectSite" />) at the
///     places <see cref="ObjectivePlaces.Sites" /> picks among its placement's candidates (without a placement, the spawn
///     sectors' defend points nearest the player's unit), each snapped to the walkable ground of the scene's A* graph, or
///     the structures of the mission objective it names (each of its selected targets' <c>Target</c>), taken out of that
///     objective and put on the player's side, or the unit the escort objective it names brought in (its
///     <see cref="EscortTarget" />'s <c>Target</c>). Its guns are switched on with them (<see cref="SiteGuns" />). In a
///     contract that defends sites the sites are set up ahead of the player's unit instead (<see cref="PlaceAhead" />), so the squad drops beside them (<see cref="SquadStart" />). Once the
///     player's unit is in the scene (or after the wait), the objective's turrets (<see cref="SiteTurrets" />) are dropped
///     around the sites (<see cref="SiteTurretDrop" />) and its artillery pieces (<see cref="SiteArtillery" />) placed beyond
///     them (<see cref="SiteArtilleryPieces" />). Enemies spot, target and hit them as the player's unit, since the game's
///     perception (<c>UnitDetector</c>), targeting and fire go by layer (6, the player's side) and projectiles damage a
///     collider through the <c>HitHandler</c> above it. A site is lost as <see cref="HeldSite" /> says. The
///     objective's objects sit at the sites' centre. Each standing site has a mark on the tac map, radar and HUD: the first
///     mark is the target's <c>Target</c>, each other a <see cref="MarkerTarget" />. A required objective marks the guns that
///     shell sites (<see cref="ForceDirector.Guns" />) as well, as targets with a line of their own in the tac map's list from
///     when the first is there. Its check is fed the sites lost, whether the mission is completed
///     (<see cref="MissionHandler._completed" />) and, when it waits for the area to be cleared, whether the area is safe
///     (<see cref="EnemyForce.AreaSafe" />, once a second) and what the force has fielded (<see cref="ForceDirector.Fielding" />).
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._completed))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective.Targets))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._selectedObjectiveTargets))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._canTakeCollisionDamage))]
[RequiresMember(typeof(EliminationScoringHandler), nameof(EliminationScoringHandler._callOnDisable))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
internal sealed class ProtectTarget : ContractTarget
{
    private const string GunsLine = "Destroy the Guns";

    // Seconds between checks of whether the area is safe.
    private const float ClearedInterval = 1f;

    private readonly List<HeldSite> _sites = [];
    private GameObject[] _siteMarks = [];
    private GameObject[] _gunMarks = [];
    private List<MarkerTarget> _gunMarkers = [];
    private ProtectTerms _terms = null!;
    private bool _placed;
    private bool _fixturesPlaced;
    private int _difficulty;
    private int _lost;
    private bool _areaSafe;
    private float _nextClearedCheck;

    /// <summary>Raised when a site other than an escorted unit is lost.</summary>
    public static event Action? SiteLost;

    /// <summary>True once its sites are set up.</summary>
    public bool IsPlaced => _placed;

    /// <summary>
    ///     The positions of the sites still standing of the running contract's active protect objectives and of the escorted
    ///     units on their way (<see cref="EscortGroup.Standing" />), which count as sites; stranded escorted units left out
    ///     when not <paramref name="stranded" />.
    /// </summary>
    public static IEnumerable<Vector2> StandingSites(bool stranded = true) => ActiveSites().Concat(EscortGroup.Standing(stranded));

    /// <summary>
    ///     The standing sites assault waves go for: those of <see cref="StandingSites" />, with stranded escorted units only
    ///     once the player's unit has been near them (<see cref="EscortGroup.Assailable" />).
    /// </summary>
    public static IEnumerable<Vector2> AssaultedSites() => ActiveSites().Concat(EscortGroup.Assailable());

    private static IEnumerable<Vector2> ActiveSites() => ShelledSites().Select(s => s.Position);

    /// <summary>The standing sites guns shell: those of the running contract's active protect objectives.</summary>
    public static IEnumerable<HeldSite> ShelledSites() =>
        ContractRun.Objectives()
            .Where(o => o.State == MissionObjective.ObjectiveState.active)
            .SelectMany(o => o.Targets ?? [])
            .OfType<ProtectTarget>()
            .Where(t => t != null)
            .SelectMany(t => t._sites.Where(s => !s.IsLost));

    /// <summary>
    ///     The sites of the running contract's protect objectives with their health and the nearest enemy unit, for
    ///     <c>dump-state</c>.
    /// </summary>
    public static string Status()
    {
        var lines = ContractRun.Objectives()
            .SelectMany(o => (o.Targets ?? []).OfType<ProtectTarget>().Where(t => t != null).Select(t => (Objective: o, Target: t)))
            .Select(p => $"{p.Objective.MissionObjectiveData.name} ({p.Objective.State}): " + string.Join(", ", p.Target._sites.Select(Describe)))
            .ToList();
        return lines.Count == 0 ? "none" : string.Join("; ", lines);
    }

    /// <summary>What the HUD says when the unit <paramref name="hold" /> holds is lost.</summary>
    public static string UnitLost(ContractObjective hold) => $"{hold.Label}: lost";

    private static string Describe(HeldSite site) =>
        site.IsLost ? "lost" : $"{site.Health} at ({site.Position.x:0}, {site.Position.y:0}), nearest enemy {NearestEnemy(site.Position):0}";

    /// <summary>The positions of its sites still standing.</summary>
    internal IEnumerable<Vector2> Standing() => _sites.Where(s => !s.IsLost).Select(s => s.Position);

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        _terms = objective.Spec!.Protect!;
        _difficulty = contract.Difficulty;
        _siteMarks = Marks(objects, "Site mark", MostSites());
        Target = _siteMarks[0];
        if (objective.Required && contract.Force != null)
            _gunMarks = Marks(objects, "Gun mark", ForceDirector.MostCounted(contract.Force, ForceSpawn.GunTag));
        _gunMarkers = _gunMarks.Select(mark => MarkerTarget.For(mark, transform.parent, new MarkLook(ObjectiveTask.Attack, true, GunsLine))).ToList();
        Markers = [.. _siteMarks.Skip(1).Select(mark => MarkerTarget.For(mark, transform.parent)), .. _gunMarkers];
    }

    private static GameObject[] Marks(GameObject objects, string name, int count)
    {
        var marks = new GameObject[count];
        for (var i = 0; i < count; i++)
        {
            marks[i] = new GameObject($"{name} {i + 1}");
            marks[i].transform.SetParent(objects.transform, false);
            marks[i].SetActive(false);
        }

        return marks;
    }

    // The most sites it can have, at least one. The structures it takes are among the targets of the objective it names.
    private int MostSites()
    {
        var sites = _terms.Structures is { } id
            ? ContractRun.Objectives().Where(o => o.MissionObjectiveData.name == id).Select(o => o.Targets?.Length ?? 0).FirstOrDefault()
            : _terms.Sites;
        return Math.Max(1, sites);
    }

    // Keeps a mark on each standing site. A hidden one is at the sites' centre, which the objective's place is without a
    // standing site (ScenePlaces).
    private void MarkSites()
    {
        for (var i = 0; i < _siteMarks.Length; i++)
        {
            var standing = i < _sites.Count && !_sites[i].IsLost;
            _siteMarks[i].transform.position = standing ? _sites[i].Position : (Vector2)Objects.transform.position;
            if (_siteMarks[i].activeSelf != standing)
                _siteMarks[i].SetActive(standing);
        }
    }

    // Keeps a mark on each living gun of the force's batteries.
    private void MarkGuns()
    {
        if (_gunMarks.Length == 0)
            return;
        var guns = ForceDirector.Guns();
        for (var i = 0; i < _gunMarks.Length; i++)
        {
            if (i < guns.Count)
                _gunMarks[i].transform.position = guns[i].Position;
            if (_gunMarks[i].activeSelf == i < guns.Count)
                continue;
            _gunMarks[i].SetActive(i < guns.Count);
            _gunMarkers[i].List();
        }
    }

    /// <inheritdoc />
    protected override ObjectiveInput? Input()
    {
        MarkGuns();
        var player = PlayerUnit.Position();
        var waited = Time.timeSinceLevelLoad >= PlacedTarget.PlayerWait;
        if (!_placed)
        {
            if (player == null && !waited)
            {
                Objects.SetActive(false);
                return null;
            }

            Place(player);
        }

        if (!_fixturesPlaced && (player != null || waited))
            PlaceFixtures(player);

        MarkSites();
        var lost = _sites.Count(s => s.IsLost);
        if (lost > _lost)
        {
            _lost = lost;
            MercHavocPlugin.Log.Info($"Objective '{Objective.Id}': {lost} of {_sites.Count} site(s) lost at {Time.timeSinceLevelLoad:0}s; " +
                                     $"nearest enemy unit {NearestEnemy(Objects.transform.position):0} units from the sites' centre; " +
                                     $"turrets {SiteTurretDrop.Status()}; artillery {SiteArtilleryPieces.Status()}");
            if (_terms.Unit != null)
            {
                HudNotices.Show(UnitLost(Objective));
            }
            else
            {
                HudNotices.Show($"{Objective.Label}: site lost ({_sites.Count - lost} of {_sites.Count} left)");
                SiteLost?.Invoke();
            }
        }

        return new ObjectiveInput(Time.deltaTime, null)
        {
            SitesTotal = _sites.Count,
            SitesLost = lost,
            AreaSafe = AreaSafe(),
            Force = _terms.UntilCleared ? ForceDirector.Fielding() : null,
            MissionCompleted = MissionCompleted()
        };
    }

    // The distance from a position to the nearest living enemy unit, for the log; NaN when none is alive.
    private static float NearestEnemy(Vector2 position) =>
        EnemyUnits.Living()
            .Select(enemy => Vector2.Distance(enemy.Position, position))
            .DefaultIfEmpty(float.NaN)
            .Min();

    /// <summary>
    ///     Sets up the sites of the running contract's active protect objectives that haven't yet, as if the player's unit
    ///     were at <paramref name="player" />, before it is in the scene; returns the positions of the required ones'
    ///     sites, which the squad drops beside (<see cref="SquadStart" />).
    /// </summary>
    public static IReadOnlyList<Vector2> PlaceAhead(Vector2 player)
    {
        var targets = ContractRun.Objectives()
            .Where(o => o.State == MissionObjective.ObjectiveState.active)
            .SelectMany(o => o.Targets ?? [])
            .OfType<ProtectTarget>()
            .Where(t => t != null)
            .ToList();
        foreach (var target in targets.Where(t => !t._placed))
            target.Place(player);
        return targets.Where(t => t.Objective.Required).SelectMany(t => t.Standing()).ToList();
    }

    // Drops the objective's turrets around its sites and places its artillery pieces beyond them, clear of the squad's
    // drop around the player's unit.
    private void PlaceFixtures(Vector2? player)
    {
        _fixturesPlaced = true;
        var turrets = SiteTurrets.Count(_terms, _difficulty);
        var artillery = SiteArtillery.Count(_terms, _difficulty);
        if (turrets + artillery == 0 || _sites.Count == 0)
            return;
        var sites = Standing().ToList();
        var turretSpots = turrets > 0 ? SiteTurretDrop.Drop(Objective.Id, sites, turrets, player, Seed) : [];
        if (artillery > 0)
            SiteArtilleryPieces.Place(Objective.Id, sites, artillery, player, turretSpots, Seed);
    }

    private void Place(Vector2? player)
    {
        _sites.AddRange(_terms.Unit is { } unit ? Escorted(unit)
            : (_terms.Structures is { } structures ? TakeStructures(structures) : Build(player)).Select(HeldSite.Of));
        if (_sites.Count > 0)
            Objects.transform.position = _sites.Aggregate(Vector2.zero, (sum, s) => sum + s.Position) / _sites.Count;
        Objects.SetActive(true);
        _placed = true;
        SiteGuns.SwitchOn(Objective.Id);
        MercHavocPlugin.Log.Info($"Objective '{Objective.Id}': protecting {_sites.Count} site(s) ({string.Join(", ", _sites)})" +
                                 (player is { } from ? $", {Vector2.Distance(from, Objects.transform.position):0} units from the player's unit" : ""));
    }

    // The unit the named escort objective brought in; none, so the objective fails, when it is gone.
    private List<HeldSite> Escorted(string id)
    {
        var escort = ContractRun.Objectives()
            .Where(o => o.MissionObjectiveData.name == id)
            .SelectMany(o => o._selectedObjectiveTargets ?? [])
            .OfType<EscortTarget>()
            .FirstOrDefault();
        if (escort != null && HeldSite.Of(escort) is { } site)
            return [site];
        MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': the unit of objective '{id}' is gone; there is nothing to protect");
        return [];
    }

    private List<GameObject> Build(Vector2? player)
    {
        var nearPlayer = Objective.Spec!.Place == null;
        var (candidates, _) = ScenePlaces.Candidates(Objective.Id, Objective.Spec.Place ?? ForcePlacement.Sectors);

        if (candidates.Count == 0)
        {
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': the map has no place for its sites; they are placed at the player's unit");
            candidates = [player is { } at ? (Vector3)at : transform.position];
        }

        var taken = TakenSites();
        var positions = ObjectivePlaces.Sites(candidates.Select(c => ScenePlaces.ToVector(c)).ToList(),
            player is { } from ? ScenePlaces.ToVector(from) : null, Seed, _terms.Sites, p => ScenePlaces.ToVector(GroundSpots.OnGround(p)), taken, nearPlayer);
        ScenePlaces.WarnOfCrowding(Objective.Id, positions, taken);
        return positions.Select((p, i) => ProtectSite.Build($"MercHavoc site {Objective.Id} {i + 1}", new Vector2(p.X, p.Y), (float)_terms.Health))
            .ToList();
    }

    // The positions of the sites the contract's other protect objectives hold, of its guns, and where its escort stops.
    private List<Numerics.Vector2> TakenSites() =>
        ContractRun.Objectives()
            .SelectMany(o => o.Targets ?? [])
            .OfType<ProtectTarget>()
            .Where(t => t != null && t != this)
            .SelectMany(t => t._sites.Where(s => s.Exists).Select(s => ScenePlaces.ToVector(s.Position)))
            .Concat(SiteGuns.Spots().Select(ScenePlaces.ToVector))
            .Concat(ContractRun.EscortSite is { } stop ? [ScenePlaces.ToVector(stop)] : [])
            .ToList();

    // The objects of the named objective's selected targets, taken from that objective so that, inactive, it no longer
    // switches them off (MissionObjective.EnableObjectiveObjects), and put on the player's side: hitboxes, enemy-layer parts
    // and cores on layer 6, weapons off, no collision damage from units ramming them, and no elimination score or salvage
    // when destroyed (CoreComponentPatch counts only cores off the player's side).
    private List<GameObject> TakeStructures(string id)
    {
        var source = ContractRun.Objectives().FirstOrDefault(o => o.MissionObjectiveData.name == id);
        if (source == null)
        {
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': objective '{id}' isn't in the scene; there is nothing to protect");
            return [];
        }

        var taken = source._selectedObjectiveTargets.Where(t => t != null && t.Target != null).ToList();
        var structures = taken.Select(t => t.Target).Distinct().ToList();
        foreach (var target in taken)
        {
            target.Target = null;
            target.enabled = false;
        }

        source.Targets = (source.Targets ?? []).Except(taken).ToArray();
        source._selectedObjectiveTargets = source._selectedObjectiveTargets.Except(taken).ToList();
        source._objectiveObjects = (source._objectiveObjects ?? []).Where(o => !structures.Contains(o)).ToArray();
        if (structures.Count == 0)
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': objective '{id}' has no structures in the scene; there is nothing to protect");
        foreach (var structure in structures)
        {
            structure.transform.SetParent(null, true);
            structure.SetActive(true);
            foreach (var hitbox in structure.GetComponentsInChildren<HitHandler>(true))
            {
                hitbox.gameObject.layer = UnitSides.PlayerLayer;
                hitbox._canTakeCollisionDamage = false;
            }

            foreach (var part in structure.GetComponentsInChildren<Transform>(true).Where(t => t.gameObject.layer == UnitSides.EnemyLayer))
                part.gameObject.layer = UnitSides.PlayerLayer;
            foreach (var core in structure.GetComponentsInChildren<CoreComponent>(true))
                core.gameObject.layer = UnitSides.PlayerLayer;
            foreach (var weapon in structure.GetComponentsInChildren<UnitWeaponHandler>(true))
                weapon.enabled = false;
            foreach (var scoring in structure.GetComponentsInChildren<EliminationScoringHandler>(true))
                scoring._callOnDisable = false;
        }

        return structures;
    }

    // Whether the area is safe (EnemyForce.AreaSafe), checked once a second while the objective waits for it.
    private bool AreaSafe()
    {
        if (!_terms.UntilCleared || Time.time < _nextClearedCheck || ContractRun.Contract is not { } contract)
            return _areaSafe;
        _nextClearedCheck = Time.time + ClearedInterval;
        _areaSafe = EnemyForce.AreaSafe(contract, EnemySpawns.Current());
        return _areaSafe;
    }
}
