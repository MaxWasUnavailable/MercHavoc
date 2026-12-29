using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.Units;
using UI.TacMap;
using UI.TacRadar;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The allies of the running contract (<see cref="Contract.Allies" />) in its mission: AI vehicles of the employer's
///     variants on the player's side, dealing the share of damage the faction's vehicles deal as enemies at the contract's
///     difficulty (<see cref="Faction.VehicleDamage" />). They are spawned at the first point of their way once the player's unit is in
///     the scene (or after <see cref="PlacedTarget.PlayerWait" /> seconds) and follow a lead that takes the way as
///     <see cref="AllyPush" /> says: they engage what they see while it drives on, and keep round it, firing at what they see,
///     while it stands. A stuck one is moved along its way (<see cref="EscortStall" />). They are no squadmates: they take no
///     orders, and losing one costs the outfit nothing but shows a notice. Each has a mark on the tac map and the radar.
///     They fight on after the mission is completed, and stand down when it fails, is left or the main unit is lost.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFailed))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFinish))]
internal sealed class AllyGroup : MonoBehaviour
{
    /// <summary>The self-check feature of a contract's allies.</summary>
    public const string FeatureName = "Contract allies";

    // A unit farther than this from where it drives to is on its way.
    private const float WalkSlack = 5f;

    private static ILogger _logger = null!;
    private static AllyGroup? _group;

    private readonly List<Ally> _units = [];
    private Contract _contract = null!;
    private Transform _lead = null!;
    private AllyPush? _push;

    private ContractAllies Allies => _contract.Allies!;

    /// <summary>
    ///     The running contract's allies fielded and lost, those that couldn't be spawned among the lost; unfieldable without
    ///     any or while the feature is disabled, null until they are fielded.
    /// </summary>
    public static TargetTally? Tally =>
        ContractRun.Contract?.Allies == null || !Features.IsEnabled(typeof(AllyGroup)) ? new TargetTally(0, 0, Unfieldable: true)
        : _group == null || _group._push == null ? null
        : new TargetTally(_group.Allies.Variants.Count, _group.Allies.Variants.Count - _group.Standing().Count(), Unfieldable: _group._units.Count == 0);

    /// <summary>The running contract's allies alive now.</summary>
    public static int Living => _group == null ? 0 : _group.Standing().Count();

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("contract-allies", Status);
        if (!Features.IsEnabled(typeof(AllyGroup)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; contracts field no allies");
            return;
        }

        ContractRun.MissionStarted += Field;
        PlayerHealthManager.OnPlayerDeath += StandDown;
        PlayerExitHandler.OnMissionFailed += StandDown;
        PlayerExitHandler.OnMissionFinish += StandDown;
    }

    /// <summary>True when <paramref name="vehicle" /> is one of the running contract's allies.</summary>
    public static bool Has(AiVehicle vehicle) => _group != null && _group._units.Any(u => u.Vehicle == vehicle);

    /// <summary>The allies with their state and where their lead is.</summary>
    public static string Status()
    {
        if (_group == null)
            return "none";
        if (_group._push is not { } push)
            return "waiting for the player's unit";
        return $"{(push.Advances ? "driving to" : "at")} '{_group.Allies.Way[push.Point]}', lead ({push.Lead.X:0}, {push.Lead.Y:0}), " +
               $"{_group.Standing().Count()} of {_group.Allies.Variants.Count} left: {string.Join(", ", _group._units)}";
    }

    private static void Field(Contract contract)
    {
        _group = null;
        if (contract.Allies == null)
            return;
        // In the mission's scene, which takes it along when it is unloaded.
        _group = new GameObject("MercHavoc allies").AddComponent<AllyGroup>();
        _group._contract = contract;
    }

    private static void StandDown()
    {
        if (_group == null)
            return;
        foreach (var unit in _group.Standing())
            unit.Vehicle.StandDown();
        _group.enabled = false;
    }

    private IEnumerable<Ally> Standing() => _units.Where(u => !u.Lost);

    private void Update()
    {
        var player = PlayerUnit.Position();
        if (_push == null)
        {
            if (player == null && Time.timeSinceLevelLoad < PlacedTarget.PlayerWait)
                return;
            _push = Spawn(player);
        }

        foreach (var unit in _units.Where(u => u is { Lost: true, Reported: false }))
        {
            unit.Report();
            _logger.Info($"Contract '{_contract.Name}': ally {unit.Name} lost at {Time.timeSinceLevelLoad:0}s, {Living} left");
            HudNotices.Show($"{unit.Name} lost");
        }

        Lead(_push, player);
        foreach (var unit in Standing())
            Rescue(unit, player);
    }

    // Moves the lead on; the units engage while it drives and gather round it while it stands.
    private void Lead(AllyPush push, Vector2? player)
    {
        var (point, advances) = (push.Point, push.Advances);
        push.Update(Time.time, Time.deltaTime, Allies.FarthestIn(ContractRun.Stage),
            Standing().Select(u => new AllyUnit(ScenePlaces.ToVector(u.Vehicle.Position), u.Vehicle.IsEngaged)).ToList(),
            player is { } at ? ScenePlaces.ToVector(at) : null);
        _lead.position = new Vector2(push.Lead.X, push.Lead.Y);
        if (push.Point == point && push.Advances == advances)
            return;
        foreach (var unit in Standing())
            unit.Vehicle.Command(push.Advances ? AiOrder.Engage : AiOrder.Follow);
        _logger.Info($"Contract '{_contract.Name}': allies {Status()} at {Time.timeSinceLevelLoad:0}s");
    }

    private void Rescue(Ally unit, Vector2? player)
    {
        var vehicle = unit.Vehicle;
        // One near the lead waits for the others to make room.
        var walking = !vehicle.IsEngaged && vehicle.Goal is { } goal && Vector2.Distance(vehicle.Position, goal) > WalkSlack &&
                      Vector2.Distance(vehicle.Position, _lead.position) > AllyPush.Together;
        if (!unit.Stall.Update(Time.time, ScenePlaces.ToVector(vehicle.Position), walking, player is { } at ? Vector2.Distance(at, vehicle.Position) : null) ||
            AiVehicleWays.Along(vehicle, vehicle.Goal ?? _lead.position, EscortStall.Step) is not { } along)
            return;
        var spot = AiVehicles.FreeSpotNear(along, GroundSpots.Walkable);
        _logger.Info($"Contract '{_contract.Name}': ally {unit.Name} was stuck at ({vehicle.Position.x:0}, {vehicle.Position.y:0}); moved to ({spot.x:0}, {spot.y:0})");
        vehicle.Teleport(spot);
    }

    private AllyPush Spawn(Vector2? player)
    {
        var way = Way(player);
        _lead = new GameObject("Lead").transform;
        _lead.SetParent(transform, false);
        _lead.position = way[0];
        var employer = ContractRules.Content?.Faction(_contract.EmployerId);
        for (var i = 0; i < Allies.Variants.Count; i++)
            try
            {
                SpawnUnit(i, way[0], employer);
            }
            catch (Exception e)
            {
                _logger.Error($"Contract '{_contract.Name}': ally '{Allies.Variants[i]}' couldn't be spawned", e);
            }

        _logger.Info($"Contract '{_contract.Name}': fielded {_units.Count} of {Allies.Variants.Count} allies, their way {string.Join(", ", way.Select(p => $"({p.x:0}, {p.y:0})"))}");
        return new AllyPush(way.Select(ScenePlaces.ToVector).ToList(), Route);
    }

    // The points of their way in the scene; one that can't be used is taken for the one before it, the first for the player's unit.
    private List<Vector2> Way(Vector2? player)
    {
        var way = new List<Vector2>();
        foreach (var name in Allies.Way)
        {
            var place = ContractRun.Point(new ForcePlacement(ForcePlacementKind.Point, name));
            if (place == null)
                _logger.Warn($"Contract '{_contract.Name}': point '{name}' on the allies' way can't be used");
            way.Add(place ?? (way.Count > 0 ? way[way.Count - 1] : player ?? Vector2.zero));
        }

        return way;
    }

    private void SpawnUnit(int index, Vector2 at, Faction? employer)
    {
        var id = Allies.Variants[index];
        var variant = UnitVariants.Current.Find(id) ?? throw new InvalidOperationException($"No variant '{id}'");
        var vehicle = VariantVehicles.Spawn(variant, AiVehicles.FreeSpotNear(at, GroundSpots.Walkable), UnitSide.Player, _lead,
            new AlliedBehaviour(employer?.FightingDistanceOf(id) ?? FightingDistance.Default),
            employer?.VehicleDamage.At(_contract.Difficulty) ?? Faction.DefaultVehicleDamage, "Allied");
        vehicle.TakesStance = false;
        var number = Allies.Variants.Take(index + 1).Count(v => v == id);
        var unit = new Ally(EscortWalk.Name(variant.ShortName, number, Allies.Variants.Count(v => v == id)), vehicle);
        _units.Add(unit);
        unit.Mark();
    }

    // The way of the ally that needs the most room.
    private IReadOnlyList<System.Numerics.Vector2> Route(System.Numerics.Vector2 from, System.Numerics.Vector2 to) =>
        Standing().OrderByDescending(u => u.Vehicle.Reach).FirstOrDefault() is { } widest
            ? AiVehicleWays.Between(widest.Vehicle, new Vector2(from.X, from.Y), new Vector2(to.X, to.Y)).Select(ScenePlaces.ToVector).ToList()
            : [];

    /// <summary>An allied unit.</summary>
    private sealed class Ally(string name, AiVehicle vehicle)
    {
        private TacMapMarker? _map;
        private TacRadarMarker? _radar;

        public string Name { get; } = name;
        public AiVehicle Vehicle { get; } = vehicle;
        public EscortStall Stall { get; } = new();
        public bool Lost => Vehicle == null || Vehicle.IsDestroyed || Vehicle.Health.IsDead;

        /// <summary>True once its loss is shown.</summary>
        public bool Reported { get; private set; }

        /// <summary>Notes that its loss is shown, and takes its marks away.</summary>
        public void Report()
        {
            Reported = true;
            // The tac map keeps the icon of a marker that is destroyed, and hides that of a disabled one.
            if (_map != null)
                _map.Enabled = false;
            if (_radar != null)
                Destroy(_radar);
        }

        /// <summary>Marks it on the tac map and the radar.</summary>
        public void Mark()
        {
            var body = Vehicle.GetComponentInChildren<Rigidbody2D>();
            var mark = new GameObject("MercHavoc ally mark");
            mark.transform.SetParent(body.transform, false);
            _map = mark.AddComponent<TacMapMarker>();
            _map.MarkerName = Name;
            _map.MarkerTexture = MarkPictures.Map(ObjectiveTask.Defend);
            _map.MarkerColor = ObjectiveMarks.Color(ObjectiveTask.Defend, false);
            _radar = mark.AddComponent<TacRadarMarker>();
            _radar.MarkerData = ObjectiveMarks.Radar(ObjectiveTask.Defend, false);
        }

        public override string ToString() => Lost
            ? $"{Name} lost"
            : $"{Name} {Vehicle.State}{(Vehicle.IsEngaged ? ", engaged" : "")} at ({Vehicle.Position.x:0}, {Vehicle.Position.y:0}), health {Vehicle.Status.HealthFraction:0.00}, shots {Vehicle.Shots}";
    }
}
