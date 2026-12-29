using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using Helper;
using ManagerData;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Piloting;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Tactics;
using MercHavoc.Common.Units;
using UnityEngine;
using UnityEngine.Events;

namespace MercHavoc.Allies;

/// <summary>
///     The AI driver of a player vehicle on either side, spawned by <see cref="AiVehicles.Spawn" />. It writes
///     <see cref="P_MoveController.MoveVector" /> in controller mode (a world-space direction for walkers, tanks and
///     wheeled vehicles alike), points the turrets at its own aim transform instead of the <c>"Pointer"</c>, perceives
///     opponents on the other side's unit layer with a line-of-sight ray, fires through
///     <see cref="PlayerWeaponHandler.Shoot" /> when a weapon faces and reaches its target, and paths over the scene's A* graph. A
///     standing tank turns its hull to bring a weapon on a narrow mount to bear (<see cref="HullTurn" />). What it does follows its
///     <see cref="Given" /> order as its <see cref="Behaviour" /> and its <see cref="Stance" /> decide (<see cref="AiConduct" />).
/// </summary>
[Feature(AiVehicles.FeatureName)]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler.Shoot))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._aimline))]
[RequiresMember(typeof(P_WalkerMoveController), nameof(P_WalkerMoveController._mouseTarget))]
[RequiresMember(typeof(P_WalkerMoveController), nameof(P_WalkerMoveController._bodyTurret))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._impulseHandler))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentArmor))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxArmor))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentShield))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxShield))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.ToggleInvulnerable))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.IsDead))]
[RequiresMember(typeof(OnPlayerDeath), nameof(OnPlayerDeath.OnPlayerDeathEvent))]
[RequiresMember(typeof(AI.Units.UnitWeaponHandler), nameof(AI.Units.UnitWeaponHandler.IsActive))]
public sealed class AiVehicle : MonoBehaviour
{
    internal const int TerrainLayer = 0;
    private const float Arrived = PlaceReached.Near;

    // How far to either side of a place to attack from the opponent is to be in sight too: as far off as a vehicle stops.
    private const float SightRoom = Arrived;

    // How near the point it drives to a vehicle keeping its leader's pace stops.
    private const float PaceArrived = 1f;

    /// <summary>How far a vehicle that stopped at its place lets it get before it drives again.</summary>
    internal const float ResumeDistance = PlaceReached.Far;

    // How far outside the room kept from the leader's vehicle a squad member drives round it.
    private const float Berth = 1.5f;

    // How near the leader's vehicle is for a vehicle on its way to its place in a position to drive round it.
    private const float RoundNear = 25f;

    private const float SpotInterval = 0.25f;
    private const float SpreadSpacing = 0.75f;
    private const float StuckWindow = 2f;
    private const float StuckProgress = 1.5f;
    private const float StuckTurn = 20f;
    private const float StuckTurnLimit = 8f;

    /// <summary>How long a stuck vehicle backs off, in seconds.</summary>
    public const float BackOffTime = 0.8f;

    private const int StrikesBeforeLeader = 2;
    private const int LoggedStrikes = 3;
    private const int StuckForGoodStrikes = 10;
    private const float StuckForGoodRadius = 5f;

    // Room beyond a wheeled vehicle's reach under which its nose or tail counts as at an obstacle, and the most looked for.
    private const float BlockedGap = 0.75f;
    private const float PerceptionInterval = 0.25f;
    private const float TurretScanInterval = 1f;
    private const float GoalJump = 2f;

    // How often an evasive vehicle looks for ground to stand on, in seconds, and how far from its leader (in follow distances),
    // from the point it holds and from where it was hit it goes for it.
    private const float CoverInterval = 0.5f;
    private const float LeaderLeash = 2f;
    private const float HoldLeash = 10f;
    private const float HoldFallBackLeash = 20f;
    private const float FallBackLeash = 30f;

    // How much nearer than its fighting distance an evasive vehicle without a place in the squad's arc lets an opponent come.
    private const float StandOffSlack = 8f;

    // How far within its detection radius a vehicle that attacks from its weapons' best range stays.
    private const float FightSlack = 12f;

    // How far off the way its position faces a standing tank's hull may be, in degrees.
    private const float FacingSlack = 5f;

    // Weapon ids are offset per vehicle, so HUD rows (matched by weapon id) keep to the player's weapons.
    private const int WeaponIdOffset = 100;

    private readonly List<Transform> _detached = [];
    private readonly StuckWatch _stuck = new(StuckWindow, StuckProgress, StuckTurn, StuckTurnLimit);
    private readonly StuckForGood _stuckForGood = new(StuckForGoodStrikes, StuckForGoodRadius);
    private readonly ForwardTurn _forwardTurn = new();
    private readonly FiringLine _line = new();
    private readonly GiveWay _giveWay = new();
    private readonly HullTurn _hullTurn = new();
    private readonly List<NarrowMount> _narrowMounts = [];
    private readonly List<Passer> _holders = [];
    private readonly AiConduct _conduct = new();
    private readonly CoverGround _cover = new();

    private Transform _aim = null!;
    private AiNavigator _navigator = null!;
    private Rigidbody2D _body = null!;
    private P_MoveController _mover = null!;
    private HealthHandler _health = null!;
    private MountedWeapon[] _weapons = [];

    // The gunner that aims the weapons, null without a gunnery, and the one the vehicle has had since it was first given one.
    private Gunner? _gunner;
    private Gunner? _ownGunner;
    private TurretHandler[] _turrets = [];

    private Transform? _templates;
    private AiPointer? _pointer;
    private Collider2D? _target;
    private bool _targetVisible;
    private Vector2? _targetSeenAt;
    private Vector2 _backOff;
    private float _backOffUntil;
    private float _nextPerception;
    private float _nextTurretScan;
    private Vector2? _goal;
    private bool _settled;
    private int _slot;
    private Vector2 _spread;
    private bool _spreadKept;
    private int _slots;
    private readonly NarrowWay _narrow = new();
    private PlaceKept _spot = PlaceKept.None;
    private float _nextSpotCheck;
    private int? _struckOutAt;
    private Yield _yield;
    private bool _arrived;
    private Footwork? _footwork;
    private ArmShield? _arms;
    private Tactician? _tactician;
    private Habitual? _habitual;
    private bool _steps;
    private bool _held;
    private bool _unnoticed;
    private readonly List<AI.Units.UnitWeaponHandler> _mounted = [];
    private readonly List<AI.Units.UnitWeaponHandler> _heldTurrets = [];
    private int _turretShots;
    private Vector2? _lastLeader;
    private bool _holdsFire;
    private bool _turningToFire;
    private bool _halted;
    private bool _aside;
    private bool _keepsPace;
    private bool _leavesFire;
    private readonly SquadStay _stay = new();
    private readonly RoundTrip _round = new();
    private readonly RoundTrip _pass = new();
    private Vector2 _threatAt;
    private Vector2 _struckAt;
    private Vector2? _coverSpot;
    private float _nextCover;
    private Vector2 _holdPosition;

    /// <summary>The vehicle's number among the AI vehicles spawned this session.</summary>
    public int Index { get; private set; }

    /// <summary>The side the vehicle fights on.</summary>
    public UnitSide Side { get; private set; }

    /// <summary>The vehicle's own loadout.</summary>
    public PlayerLoadoutData Loadout { get; private set; } = null!;

    /// <summary>The transform the vehicle follows, such as the player's vehicle; null for none.</summary>
    public Transform? Leader { get; set; }

    /// <summary>The order the vehicle was given.</summary>
    public UnitOrder Given { get; private set; } = UnitOrder.Follow;

    /// <summary>What the order the vehicle was given comes down to.</summary>
    public AiOrder Order => Given.Drive;

    /// <summary>What the vehicle does, as its <see cref="Behaviour" /> and its <see cref="Stance" /> decided from <see cref="Order" />.</summary>
    public AiOrder ActingOn => _conduct.Drive;

    /// <summary>How boldly the vehicle carries out its orders; null, as spawned, to carry them out as they are. Setting the one it has changes nothing.</summary>
    public Stance? Stance
    {
        get => _conduct.Stance;
        set
        {
            if (value == _conduct.Stance)
                return;
            _conduct.Stance = value;
            Decide();
        }
    }

    /// <summary>
    ///     How well the vehicle shoots; null, as spawned, to fire at once at the centre of its target. Its mounted turrets, which
    ///     aim by themselves, shoot the same with any.
    /// </summary>
    public GunnerySkill? Gunnery
    {
        get => _gunner?.Skill;
        set
        {
            _gunner = null;
            if (value != null)
            {
                _gunner = _ownGunner ??= new Gunner(this, _weapons, value);
                _gunner.Skill = value;
            }

            foreach (var weapon in _weapons)
                weapon.GoOffAt(_gunner?.AimPointOf(weapon));
        }
    }

    /// <summary>
    ///     What the vehicle does where it stands in a fight; null, as spawned, to stand still. It changes no order or stance: the
    ///     vehicle stays within <see cref="Sidestep.Reach" /> of where they have it stand.
    /// </summary>
    public PilotingLevel? Piloting
    {
        get => _footwork?.Level;
        set => _footwork = value is { } level ? new Footwork(this) { Level = level } : null;
    }

    /// <summary>
    ///     How the vehicle picks its target and where it attacks one from while its order and stance leave that open; null, as
    ///     spawned, for the nearest target from where its squad has it stand.
    /// </summary>
    public TacticsLevel? Tactics
    {
        get => _tactician?.Level;
        set => _tactician = value is { } level ? new Tactician(this) { Level = level } : null;
    }

    /// <summary>What the vehicle's pilot does of their own accord where order, stance and <see cref="Tactics" /> leave it open; null, as spawned, for nothing.</summary>
    public DrivingHabit? Habit
    {
        get => _habitual?.Habit;
        set => _habitual = value == null ? null : new Habitual(this, value);
    }

    /// <summary>
    ///     Tells the vehicle of its <paramref name="arms" />, those with a hitbox of their own, so that with the piloting for it
    ///     (<see cref="PilotingLevel.TurnsGoodSide" />) it keeps the better one in front.
    /// </summary>
    public void SetArms(IReadOnlyList<VehicleArm> arms) => _arms = ArmShield.Of(this, arms, _weapons);

    /// <summary>True for a vehicle that knows of an arm on either side, one of which it can keep in front.</summary>
    internal bool HasArms => _arms != null;

    /// <summary>False for a vehicle that is never told how to fight, such as an escorted one.</summary>
    public bool TakesStance { get; set; } = true;

    /// <summary>Where the vehicle stands to do what it does.</summary>
    public Footing Footing => _conduct.Footing;

    /// <summary>The ranges and limits the vehicle fights and moves by: its <see cref="Behaviour" />'s, as its <see cref="Stance" /> changes them.</summary>
    public AiTuning Tuning => _conduct.Tuning(Behaviour);

    /// <summary>
    ///     Where a holding vehicle stays: where it was when told to hold, its place in the position it was told to take, or its place
    ///     by the ward it guards.
    /// </summary>
    public Vector2 HoldPosition => HeldPosition?.PlaceOf(this) ?? Guard?.PlaceOf(this) ?? _holdPosition;

    /// <summary>The position the vehicle was told to take, with the others given the same order; null for none.</summary>
    internal HeldPosition? HeldPosition { get; private set; }

    /// <summary>What the vehicle shares with the others given the same Guard order; null without one.</summary>
    internal Guard? Guard { get; private set; }

    /// <summary>What the vehicle shares with the others given the same Focus Fire or Flank order; null without one.</summary>
    internal MarkedOpponent? GivenMark { get; private set; }

    /// <summary>The opponent the vehicle attacks on such an order: <see cref="GivenMark" /> while it attacks; else null.</summary>
    internal MarkedOpponent? Mark => ActingOn == AiOrder.Engage ? GivenMark : null;

    /// <summary>Where the opponent of the vehicle's Focus Fire or Flank order was last seen; null without one.</summary>
    public Vector2? MarkedAt => GivenMark?.At;

    /// <summary>Where the vehicle stands to attack on a Focus Fire or Flank order; null while it has no place for it.</summary>
    public Vector2? AttackPlace { get; private set; }

    /// <summary>How the vehicle carries out its orders.</summary>
    public IAiBehaviour Behaviour { get; set; } = StandardBehaviour.Instance;

    /// <summary>
    ///     True when the vehicle, following a squad's leader, keeps a place in the squad's rear block rather than among its
    ///     members (<see cref="AiSquad" />): behind them, never in the engaging arc, halting behind while they engage.
    /// </summary>
    public bool Rear { get; set; }

    /// <summary>
    ///     True while no opponent notices the vehicle: the game's unit detectors and the AI vehicles of the other side pass
    ///     over it, as if it weren't there. Shots and blasts still hit it.
    /// </summary>
    public bool Unnoticed
    {
        get => _unnoticed;
        set
        {
            if (_unnoticed == value)
                return;
            _unnoticed = value;
            AiVehicles.SetUnnoticed(transform, _detached, value);
        }
    }

    /// <summary>
    ///     True while the vehicle holds its fire: it still sees opponents and aims at them, but neither its weapons nor its
    ///     mounted turrets fire.
    /// </summary>
    public bool HoldsFire
    {
        get => _holdsFire;
        set
        {
            if (_holdsFire == value)
                return;
            _holdsFire = value;
            if (value)
            {
                _heldTurrets.AddRange(_mounted.Where(t => t != null && t.IsActive));
                foreach (var turret in _heldTurrets)
                    turret.IsActive = false;
            }
            else
            {
                foreach (var turret in _heldTurrets.Where(t => t != null))
                    turret.IsActive = true;
                _heldTurrets.Clear();
            }
        }
    }

    /// <summary>True while it sees an opponent within its detection radius, which it fires on unless it holds its fire.</summary>
    public bool IsEngaged => !IsDestroyed && !IsStoodDown && _target != null && _targetVisible;

    /// <summary>True once the vehicle is destroyed.</summary>
    public bool IsDestroyed { get; private set; }

    /// <summary>True once the vehicle is out of the fight (<see cref="StandDown" />).</summary>
    public bool IsStoodDown { get; private set; }

    /// <summary>The vehicle body's position.</summary>
    public Vector2 Position => _body.position;

    /// <summary>
    ///     The speed the vehicle's engine holds on a straight with a free way, in units per second: its force against the
    ///     body's drag (the move controllers' <c>CalculateMaxSpeed</c>); 0 for a controller of another kind.
    /// </summary>
    public float TopSpeed => _mover switch
    {
        P_WalkerMoveController walker => walker.EngineForce,
        P_TankMoveController tank => tank.Acceleration,
        P_WheeledMoveController wheeled => wheeled.Acceleration,
        _ => 0f
    } / (_body.mass * Mathf.Max(_body.linearDamping, 0.01f));

    /// <summary>The way the vehicle's body faces.</summary>
    public Vector2 Facing => _body.transform.right;

    /// <summary>The vehicle's pooled health.</summary>
    public HealthHandler Health => _health;

    /// <summary>The vehicle's health pools, hits taken and whether it was destroyed, also when its death is still pending.</summary>
    public AiStatus Status => new(_health._currentHealth, _health._maxHealth, _health._currentArmor, _health._maxArmor,
        _health._currentShield, _health._maxShield, IsDestroyed || _health.IsDead, HitsTaken);

    /// <summary>The hits the vehicle has taken.</summary>
    public int HitsTaken { get; private set; }

    /// <summary>The shots its weapons and mounted turrets have fired.</summary>
    public int Shots
    {
        get
        {
            var shots = _turretShots;
            foreach (var weapon in _weapons)
                shots += weapon.Shots;
            return shots;
        }
    }

    /// <summary>The factor on the damage the vehicle deals (<see cref="ScaleDamage" />); 1 as spawned.</summary>
    public double DamageFactor { get; private set; } = 1;

    /// <summary>"destroyed", or the order and the one acted on if the behaviour changed it.</summary>
    public string State => IsDestroyed ? "destroyed" : IsStoodDown ? "stood down" : ActingOn == Order ? Order.ToString() : $"{Order} (acting on {ActingOn})";

    /// <summary>What the side flip changed on an enemy-side vehicle, for the log; null on the player's side.</summary>
    internal string? Flip { get; private set; }

    /// <summary>
    ///     The inactive object holding the vehicle's own projectile templates: flipped ones on the enemy side, those of
    ///     <see cref="ScaleDamage" /> on the player's; null for a player-side vehicle at full damage.
    /// </summary>
    public Transform? Templates => _templates;

    /// <summary>The inactive object holding the vehicle's clones of the projectiles that steer to a pointer.</summary>
    public Transform? PointerTemplates => _pointer?.Templates;

    /// <summary>The navigator that finds the vehicle's way.</summary>
    internal AiNavigator Navigation => _navigator;

    /// <summary>The stuck strikes since the vehicle last got where it was going or what it acts on changed.</summary>
    internal int StuckStrikes => _stuck.Strikes;

    /// <summary>True while the vehicle backs off after a stuck strike.</summary>
    internal bool IsBackingOff => Time.time < _backOffUntil;

    /// <summary>True while a squad member stands at its place.</summary>
    internal bool IsSettled => _settled;

    /// <summary>The vehicle body's velocity.</summary>
    internal Vector2 Velocity => _body.linearVelocity;

    /// <summary>The way the vehicle backs off after its last stuck strike.</summary>
    internal Vector2 BackOffMove => _backOff;

    /// <summary>True while the vehicle stands where it was going, or as near as a vehicle standing there lets it.</summary>
    internal bool IsArrived => _arrived;

    /// <summary>How the vehicle gave way on its last step.</summary>
    internal Yield GivingWay => _yield;

    /// <summary>True while the vehicle stands short of where it was going because another vehicle holds the place.</summary>
    internal bool IsGoalHeld => _held;

    /// <summary>How far the vehicle's hull reaches from its centre.</summary>
    public float Reach { get; private set; } = 1f;

    /// <summary>True when the vehicle is a member of a squad: of the player's side, following a vehicle, and not in its rear block.</summary>
    public bool InSquad => !Rear && AiSquads.Of(this) != null;

    /// <summary>The way the formation of the vehicle's squad faces; null outside a squad.</summary>
    public Vector2? SquadFacing => AiSquads.Of(this) is { } squad ? AiSquads.Unity(squad.Front.Facing) : null;

    /// <summary>Where the vehicle drives to; null while it stands.</summary>
    public Vector2? Goal => _goal;

    /// <summary>Where a squad member stands to keep station, on its grid; null while it follows the leader point or is in no squad.</summary>
    internal Vector2? SquadPlace { get; private set; }

    /// <summary>Where a squad member keeps station; null while it follows the leader point or is in no squad.</summary>
    internal Vector2? SquadStation { get; private set; }

    /// <summary>What a squad member keeps.</summary>
    internal PlaceKept SquadSpotKept => _spot;

    /// <summary>The number, from 0, of the place a squad member keeps in its squad's shape.</summary>
    internal int SquadNumber => _slot;

    /// <summary>The length of the drive input the vehicle's controller has.</summary>
    internal float DriveInput => _mover.MoveVector.magnitude;

    /// <summary>The drag on the vehicle's body: its speed nears what its engine holds by this part of the difference a second.</summary>
    internal float Damping => _body.linearDamping;

    /// <summary>The opponent the vehicle closes on or fires at; null for none.</summary>
    public Collider2D? EngageTarget => _target;

    /// <summary>Where <see cref="EngageTarget" /> is, or was last seen when it <see cref="IsTargetOutOfSight" />.</summary>
    internal Vector2 TargetAt => _targetSeenAt ?? (Vector2)_target!.bounds.center;

    /// <summary>True for a squad member's target that nobody in its squad has in sight.</summary>
    internal bool IsTargetOutOfSight => _targetSeenAt != null;

    /// <summary>How often the leader, as a goal, has jumped by more than <see cref="GoalJump" /> while the vehicle followed it.</summary>
    internal int GoalMoves { get; private set; }

    /// <summary>How long the vehicle has followed its leader, in seconds.</summary>
    internal float FollowTime { get; private set; }

    internal void Setup(int index, PlayerLoadoutData loadout, UnitSide side, Transform? leader, IAiBehaviour behaviour, List<Transform> detached)
    {
        Index = index;
        Side = side;
        Loadout = loadout;
        Leader = leader;
        Behaviour = behaviour;
        _detached.AddRange(detached);
        _body = GetComponentInChildren<Rigidbody2D>();
        _mover = GetComponentInChildren<P_MoveController>();
        _health = GetComponent<HealthHandler>();
        _navigator = Navigator();
        LoadLoadout();
        SizeHealth();
        // Before the side flip: a weapon's damage is counted through prefabs, which the flip's templates aren't.
        _weapons = GetComponentsInChildren<PlayerWeaponHandler>().Select(handler => new MountedWeapon(handler, _body.transform)).ToArray();
        if (side == UnitSide.Enemy)
            FlipSide();

        _aim = new GameObject("AiAim").transform;
        _aim.SetParent(transform, false);
        _aim.position = _body.position + (Vector2)_body.transform.right * 10f;
        _holdPosition = _body.position;

        foreach (var weapon in _weapons)
            PrepareWeapon(weapon);
        // Mounted turret modules are units of their own that aim and fire by themselves.
        foreach (var turret in GetComponentsInChildren<AI.Units.UnitWeaponHandler>())
        {
            _mounted.Add(turret);
            CountShots(turret.GetComponent<IWeaponHandler>(), () => _turretShots++);
        }

        TakePointer();
        enabled = true;
    }

    /// <summary>Gives the vehicle <paramref name="order" />; a hold order holds where the vehicle is now.</summary>
    public void Command(AiOrder order) => Command(UnitOrder.Of(order));

    /// <summary>
    ///     Gives the vehicle <paramref name="order" />, which it carries out as what the order comes down to
    ///     (<see cref="UnitOrder.Drive" />). A vehicle that is to stay holds its place among those given the same position to take
    ///     (<see cref="MercHavoc.Allies.HeldPosition" />) or by the same ward (<see cref="MercHavoc.Allies.Guard" />), or where it is
    ///     now without one. A Focus Fire or Flank order becomes Follow once its opponent is destroyed or lost, a Guard order once
    ///     its ward is gone or home, and a Flank order Engage for a vehicle without a place on the flank.
    /// </summary>
    public void Command(UnitOrder order)
    {
        Given = order;
        GivenMark = MarkedOpponent.Of(order);
        Guard = MercHavoc.Allies.Guard.Of(order);
        AttackPlace = null;
        HeldPosition = order.Kind == OrderKind.TakePosition ? MercHavoc.Allies.HeldPosition.Of(order) : null;
        if (Order == AiOrder.Hold)
            _holdPosition = _body.position;
        LeaveCover();
        ClearStrikes();
        LeavePlace();
        _nextSpotCheck = 0f;
        _round.Forget();
        _struckOutAt = null;
        Decide();
    }

    /// <summary>
    ///     Takes the vehicle out of the fight for good: it stops, holds its fire, takes no more damage and no longer draws
    ///     fire. The vehicle stays in the scene.
    /// </summary>
    public void StandDown()
    {
        if (IsStoodDown)
            return;
        IsStoodDown = true;
        _health.ToggleInvulnerable(true);
        Disarm();
    }

    /// <summary>
    ///     Multiplies the damage the vehicle deals by <paramref name="factor" />: its weapons' and that of its projectile
    ///     templates, which are its own (<see cref="DamageScale" />). A player-side vehicle, which fires shared projectile
    ///     prefabs as spawned, gets templates of its own first (<see cref="OwnProjectiles" />). Returns what was scaled, for the log.
    /// </summary>
    /// <exception cref="InvalidOperationException">The factor isn't positive, or damage scaling is disabled.</exception>
    public string ScaleDamage(double factor)
    {
        if (factor <= 0)
            throw new InvalidOperationException($"Damage factor {factor} isn't positive");
        if (!DamageScale.IsAvailable)
            throw new InvalidOperationException($"Feature '{DamageScale.FeatureName}' is disabled");

        if (_templates == null)
            OwnTheProjectiles();
        // Every projectile of an enemy-side vehicle is among its flipped templates.
        IEnumerable<GameObject> roots = [gameObject, _templates!.gameObject];
        if (Side == UnitSide.Player && _pointer != null)
            roots = roots.Append(_pointer.Templates.gameObject);
        var scaled = DamageScale.Apply(roots, factor);
        DamageFactor *= factor;
        return scaled;
    }

    private void OwnTheProjectiles()
    {
        var own = new OwnProjectiles($"{name} own templates");
        own.Attach(gameObject);
        if (_pointer != null)
            own.Attach(_pointer.Templates.gameObject);
        _templates = own.Templates;
    }

    /// <summary>Moves the vehicle to <paramref name="position" />, where a holding vehicle without a position to take then holds.</summary>
    public void Teleport(Vector2 position)
    {
        _body.position = position;
        _body.linearVelocity = Vector2.zero;
        _navigator.Drop();
        ClearStrikes();
        _settled = false;
        _stay.Reset();
        _struckOutAt = null;
        LeaveCover();
        _backOffUntil = 0f;
        _holdPosition = position;
    }

    // Sized by the hull's solid colliders, spawned unrotated (its avoidance objects aside): the room it needs to turn, and
    // its half width. Wheeled vehicles turn only while moving.
    private AiNavigator Navigator()
    {
        var hull = GetComponentsInChildren<Collider2D>()
            .Where(c => c.attachedRigidbody == _body && !c.isTrigger && !_detached.Any(c.transform.IsChildOf))
            .ToList();
        if (hull.Count == 0)
            return new AiNavigator(1f, 1f, _mover is not P_WheeledMoveController);
        var bounds = hull[0].bounds;
        foreach (var collider in hull.Skip(1))
            bounds.Encapsulate(collider.bounds);
        Reach = Mathf.Max(bounds.extents.x, bounds.extents.y);
        return new AiNavigator(Reach, Mathf.Min(bounds.extents.x, bounds.extents.y), _mover is not P_WheeledMoveController);
    }

    private void LoadLoadout()
    {
        Loadout.CalculateWeight();
        _body.mass = Loadout.TotalWeight;
        foreach (var spawner in GetComponentsInChildren<P_WeaponSpawner>().Where(s => s.isActiveAndEnabled))
            spawner.LoadWeapon(Loadout);
        foreach (var spawner in GetComponentsInChildren<P_ModuleMountSpawner>().Where(s => s.isActiveAndEnabled))
            spawner.LoadModule(Loadout);
    }

    // The player's pool is sized by PlayerHealthHandler from the active loadout; an AI vehicle sizes its own from its loadout.
    private void SizeHealth()
    {
        var maxHealth = ModifierHelperClass.CalculateMaxHealth(Loadout);
        var maxArmor = ModifierHelperClass.CalculateMaxArmor(Loadout);
        var maxShield = ModifierHelperClass.CalculateMaxShield(Loadout);
        _health.SetHealth(maxHealth, maxHealth);
        _health.SetArmor(maxArmor, maxArmor);
        _health.SetShield(maxShield, maxShield);
        var healthRegen = ModifierHelperClass.CalculateHealthRegeneration(Loadout);
        var armorRegen = ModifierHelperClass.CalculateArmorRegeneration(Loadout);
        var shieldRegen = ModifierHelperClass.CalculateShieldRegeneration(Loadout);
        _health.SetRegeneration(healthRegen > 0f || armorRegen > 0f || shieldRegen > 0f, healthRegen, armorRegen, shieldRegen);
        _health._impulseHandler = null;
        _health.OnDeath.AddListener(Die);
        _health.OnDamaged.AddListener(OnDamaged);
    }

    // Moves the vehicle, its loaded weapons and the projectiles they spawn to the enemy side; after the loadout is
    // loaded, since loading instantiates the weapons.
    private void FlipSide()
    {
        var flip = new SideFlip($"{name} side templates");
        _templates = flip.Templates;
        flip.Apply(gameObject);
        Flip = flip.Describe();
    }

    // Points the weapons at what the vehicle aims at instead of the player's pointer; after the side flip, whose templates
    // are the projectiles of an enemy-side vehicle.
    private void TakePointer()
    {
        _pointer = new AiPointer($"{name} pointer templates");
        _pointer.MoveTo(_aim.position);
        _pointer.Attach(gameObject);
        if (_templates != null)
            _pointer.Attach(_templates.gameObject);
    }

    private void PrepareWeapon(MountedWeapon weapon)
    {
        var handler = weapon.Handler;
        handler.SetWeaponId(WeaponIdOffset * Index + handler.WeaponId);
        if (handler._aimline != null)
            handler._aimline.gameObject.SetActive(false);
        handler._aimline = null;
        CountShots(handler.GetComponent<IWeaponHandler>(), () => weapon.Shots++);
    }

    private static void CountShots(IWeaponHandler? handler, UnityAction shot)
    {
        switch (handler)
        {
            case ProjectileWeaponHandler projectile: projectile.OnShoot.AddListener(shot); break;
            case BeamWeaponHandler beam: beam.OnShoot.AddListener(shot); break;
            case WeaponHandler basic: basic.OnShoot.AddListener(shot); break;
        }
    }

    private void Update()
    {
        if (IsDestroyed || IsStoodDown)
            return;

        if (Time.time >= _nextTurretScan)
        {
            _nextTurretScan = Time.time + TurretScanInterval;
            _turrets = GetComponentsInChildren<TurretHandler>();
        }

        if (Time.time >= _nextPerception)
        {
            _nextPerception = Time.time + PerceptionInterval;
            GivenMark?.Look(Leader);
            if (GivenMark is { IsOver: true } || Guard is { IsOver: true })
                Command(AiOrder.Follow);
            Perceive();
            _habitual?.Look(_targetVisible ? _target : null);
            Decide();
        }

        // Without a target in sight the pointer stays where the last one was.
        var engaging = IsEngaged;
        var gunner = engaging ? _gunner : null;
        var firesAt = engaging ? null : _habitual?.FiresAt;
        _aim.position = engaging ? _target!.bounds.center : firesAt ?? AimWhenIdle();
        if (engaging)
            _pointer!.MoveTo(gunner?.PointAt(_body.position, _target!) ?? _aim.position);
        gunner?.AimAt(_target!);
        _arms?.Step();
        foreach (var turret in _turrets)
            if (turret is P_TurretHandler)
                turret.Target = AimOf(gunner, turret);
        if (_mover is P_WalkerMoveController walker)
            walker._mouseTarget = walker._bodyTurret == null ? _aim : AimOf(gunner, walker._bodyTurret);
        _mover.Target = _aim;

        if (engaging && !HoldsFire && gunner is null or { IsReady: true })
            Fire(_target!);
        else if (firesAt is { } at && !HoldsFire)
            FireAt(at);
    }

    private Transform AimOf(Gunner? gunner, TurretHandler turret)
    {
        var weaponAim = gunner?.AimOf(turret);
        var aim = weaponAim == null ? _aim : weaponAim;
        return _arms is { } arms && IsEngaged && Piloting >= PilotingLevel.TurnsGoodSide ? arms.Aim(turret, aim) : aim;
    }

    private void FixedUpdate()
    {
        if (IsDestroyed || IsStoodDown)
            return;

        _mover.ControllerInput = true;
        _mover.MoveVector = TurnToFire(Steer());
    }

    // Strikes count toward one destination, so a change of what the vehicle acts on or where it stands for it clears them.
    // A vehicle that falls back goes on knowing of its opponent once it has lost it. One that comes back from a chase drives
    // to its place afresh.
    private void Decide()
    {
        var (drive, footing) = (ActingOn, Footing);
        if (_target != null)
            _threatAt = TargetAt;
        var contact = new Contact(_target != null || footing == Footing.FallBack, _target != null && _targetVisible, (_threatAt - Place).magnitude, false);
        var status = Status;
        var most = status.MaxHealth + status.MaxArmor + status.MaxShield;
        var condition = most <= 0f ? 0f : (status.Health + status.Armor + status.Shield) / most;
        _conduct.Decide(Behaviour, Order, Situation(), contact, condition, Time.time);
        if (drive == ActingOn && footing == Footing)
            return;
        ClearStrikes();
        LeaveCover();
        if (drive != ActingOn)
        {
            _settled = false;
            _stay.Reset();
        }

        _struckAt = _body.position;
    }

    // What the vehicle keeps near to: the point it holds, or its leader, or itself without either.
    private Vector2 Place => Order == AiOrder.Hold ? HoldPosition : Leader != null ? (Vector2)Leader.position : _body.position;

    private AiSituation Situation() =>
        new(Status.HealthFraction, _target != null, Leader == null ? null : ((Vector2)Leader.position - _body.position).magnitude,
            _weapons.Where(weapon => weapon.IsActive).Select(weapon => weapon.Stats).ToList());

    private Vector2 AimWhenIdle()
    {
        // A pilot who watches the rear turns to an opponent as soon as the squad knows of one, before seeing it.
        if (!TakesPosition && _habitual?.IdleWay is { } idle)
            return _target == null ? _body.position + idle * 10f : TargetAt;
        var velocity = _body.linearVelocity;
        return velocity.sqrMagnitude > 1f ? _body.position + velocity.normalized * 10f
            : PositionFacing is { } way ? _body.position + way * 10f : (Vector2)_aim.position;
    }

    // The way the vehicle faces at its place in the position it holds; null on its way there and without one.
    private Vector2? PositionFacing =>
        Given.Facing is { } facing && _arrived && TakesPosition ? AiSquads.Unity(facing) : null;

    // True while the vehicle goes to its place in a position or by its ward, or stands there.
    private bool TakesPosition => (HeldPosition != null || Guard != null) && ActingOn == AiOrder.Hold && Footing == Footing.Ordered;

    // Takes an opponent in sight within the detection radius for its target: the one its order marks, else the one its Tactics
    // and the pilot's Habit choose, or the nearest without them. An aggressive vehicle that isn't told to attack leaves those too
    // far off to chase out of the choice while the nearest isn't. With none in sight, a squad member takes the nearest its squad
    // knows of, where that was last seen, one whose leader is gone none, and any other vehicle the nearest there is, within the
    // radius its order has it search.
    private void Perceive()
    {
        var tuning = Tuning;
        var position = _body.position;
        var radius = StanceRules.SearchRadius(Order, Stance, tuning.DetectionRadius, tuning.EngageSearchRadius);
        var squad = Rear ? null : AiSquads.Of(this);
        var onlySeen = squad != null || LostLeader;
        var candidates = Physics2D.OverlapCircleAll(position, onlySeen ? tuning.DetectionRadius : radius, 1 << Side.OpposingLayer())
            .Where(c => c.GetComponentInParent<HitHandler>() != null && !AiVehicles.IsUnnoticed(c.gameObject))
            .OrderBy(c => Mark?.IsAt(c) == true ? 0 : 1)
            .ThenBy(c => ((Vector2)c.bounds.center - position).sqrMagnitude)
            .ToList();
        candidates = Clear(candidates, Sees);

        _target = null;
        _targetVisible = false;
        _targetSeenAt = null;
        foreach (var candidate in candidates)
        {
            if (!onlySeen)
                _target ??= candidate;
            if (!Sees(candidate))
                continue;
            if (Stance == MercHavoc.Common.Orders.Stance.Aggressive && Order != AiOrder.Engage && InChase(candidate))
                candidates = candidates.Where(InChase).ToList();
            var wanted = _habitual?.Wanted(candidate, candidates, Sees);
            _target = Mark?.IsAt(candidate) == true ? candidate : _tactician?.Choose(candidate, candidates, Sees, wanted) ?? wanted ?? candidate;
            _targetVisible = true;
            _gunner?.See(_target);
            return;
        }

        if (squad != null)
            (_target, _targetSeenAt) = squad.Known(position, radius, Mark);
        // A vehicle that sees no one starts afresh on the next firing line.
        _line.Reset();

        bool Sees(Collider2D hitbox) => ((Vector2)hitbox.bounds.center - position).magnitude <= tuning.DetectionRadius && InSight(position, hitbox);

        bool InChase(Collider2D hitbox) => StanceRules.InChase(((Vector2)hitbox.bounds.center - Place).magnitude, ActingOn == AiOrder.Engage);
    }

    // True for a squad member whose leader is gone from the scene, which leaves it without a squad.
    private bool LostLeader => Side == UnitSide.Player && !Rear && !ReferenceEquals(Leader, null) && Leader == null;

    // Terrain blocks sight; the first opponent hitbox on the way counts as seeing the target.
    private bool InSight(Vector2 from, Collider2D target)
    {
        var opponents = Side.OpposingLayer();
        var to = (Vector2)target.bounds.center;
        var hit = Physics2D.Raycast(from, (to - from).normalized, (to - from).magnitude + 1f, (1 << TerrainLayer) | (1 << opponents));
        return hit.collider != null && hit.collider.gameObject.layer == opponents;
    }

    private void Fire(Collider2D target)
    {
        foreach (var weapon in _weapons)
            if (weapon.IsActive && Bears(weapon, target) && weapon.Reaches(target) && !weapon.HoldsFor(KeptOff(weapon, target), Time.time) &&
                !(weapon.IsLoaded && HurtsOwnSide(weapon, AimOf(weapon, target))))
                weapon.Handler.Shoot();
    }

    // True if a shot of the weapon set to go off at a point, with the weapon pointing a way or as it does, would hurt the vehicle's own side.
    private bool HurtsOwnSide(MountedWeapon weapon, Vector2 aim, Vector2? way = null) => weapon.OwnBurst(aim, way) is { } burst && OwnSide.IsIn(burst, Side);

    // The opponents a vehicle that has nothing but weapons whose bursts hurt its own side can fire at without that, and the one
    // its order marks; all of them for any other vehicle, or when it sees none of those.
    private List<Collider2D> Clear(List<Collider2D> candidates, Func<Collider2D, bool> sees)
    {
        var weapons = _weapons.Where(weapon => weapon.IsActive).ToList();
        if (weapons.Count == 0 || weapons.Any(weapon => !weapon.BurstHurtsOwnSide))
            return candidates;
        var clear = candidates.Where(c => Mark?.IsAt(c) == true || weapons.Any(weapon => !HurtsOwnSide(weapon, c.bounds.center, (Vector2)c.bounds.center - _body.position))).ToList();
        return clear.Any(sees) ? clear : candidates;
    }

    private Vector2 AimOf(MountedWeapon weapon, Collider2D target) => _gunner?.AimOf(weapon) ?? (Vector2)target.bounds.center;

    private bool Bears(MountedWeapon weapon, Collider2D target) => Mathf.Abs(weapon.Off(AimOf(weapon, target))) <= Tuning.FireConeDegrees;

    // The damage per second of the loaded weapons in reach of the target that the recoil of this one keeps from bearing on it
    // (Common's KickHold).
    private float KeptOff(MountedWeapon weapon, Collider2D target)
    {
        var kick = weapon.Kick(_body);
        var damage = 0f;
        foreach (var other in _weapons)
            if (other != weapon && other.IsActive && !other.Handler.IsReloading() && weapon.TurnsWith(other) is { } speed && !Bears(other, target) &&
                KickHold.KeepsOff(kick, other.Off(AimOf(other, target)), speed) && other.Reaches(target))
                damage += other.Stats.Damage;
        return damage;
    }

    // Fires every weapon that faces a point and reaches it, except those whose bursts hurt the vehicle's own side: nobody sees
    // what stands there.
    private void FireAt(Vector2 point)
    {
        foreach (var weapon in _weapons.Where(weapon => weapon.IsActive && !weapon.BurstHurtsOwnSide))
        {
            var mount = weapon.Handler.transform;
            var to = point - (Vector2)mount.position;
            if (Vector2.Angle(mount.right, to) <= Tuning.FireConeDegrees && to.magnitude <= weapon.Stats.Reach)
                weapon.Handler.Shoot();
        }
    }

    // Steers along the path to where the order takes the vehicle. A vehicle that makes no progress backs off and paths
    // again (StuckWatch).
    private Vector2 Steer()
    {
        var hampered = _yield != Yield.None;
        _arrived = _held = _keepsPace = _leavesFire = _steps = false;
        _yield = Yield.None;
        if (Time.time < _backOffUntil)
            return _backOff;

        var position = _body.position;
        AttackPlace = null;
        var goal = StanceGoal(position) ?? MarkGoal(position) ?? ActingOn switch
        {
            AiOrder.Follow when Leader != null => FollowPoint(position, hampered),
            AiOrder.Hold => HoldPoint(position),
            AiOrder.Engage when _target != null => (SquadEngageSpot() ?? EngagePoint(position)) is { } point ? _navigator.Snap(point) : null,
            AiOrder.Engage when Leader != null => FollowPoint(position, hampered),
            _ => null
        };
        _goal = goal;
        var speed = Tuning.Speed;
        if (speed <= 0f)
        {
            _stuck.Pause();
            return Vector2.zero;
        }

        var passers = Passers();
        var arrived = _keepsPace ? PaceArrived : goal is { } bound && _footwork?.Keeps(bound) == true ? PlaceReached.Far : Arrived;
        _held = goal != null && !_leavesFire && (goal.Value - position).magnitude >= arrived && IsHeld(_keepsPace ? SquadPlace!.Value : TakesPosition ? _navigator.Snap(HoldPosition) : goal.Value, position, passers);
        if (goal == null || (goal.Value - position).magnitude < arrived || _held)
        {
            _arrived = true;
            ClearStrikes();
            var step = StepAbout(position, goal, hampered, passers);
            _steps = step != Vector2.zero;
            return AiSquads.Unity(GiveWayTo(position, step, passers).Move);
        }

        _footwork?.Leave();
        var next = _navigator.Next(position, goal.Value);
        if (next == null)
        {
            _stuck.Pause();
            return AiSquads.Unity(GiveWayTo(position, Vector2.zero, passers).Move);
        }

        next = RoundStanding(position, next.Value, passers);
        var top = TopSpeed;
        var ease = Mathf.Clamp01((goal.Value - position).magnitude / 6f);
        if ((_keepsPace || TakesPosition) && top > 0f)
        {
            speed = Mathf.Min(speed, KeepPace.Speed((goal.Value - position).magnitude) / top);
            ease = 1f;
        }

        // An engine's force goes with the input of walkers and with its square for the others.
        var move = (next.Value - position).normalized * ease * Throttle.Input(speed, squared: _mover is not P_WalkerMoveController);
        var stationed = _keepsPace || TakesPosition;
        if (_mover is P_WheeledMoveController || stationed && _mover is P_TankMoveController)
            move = TurnForward(move, stationed && (goal.Value - position).magnitude > ForwardTurn.Reversing);
        // A vehicle giving way isn't stuck, until it has given way for longer than its patience, nor is one keeping pace at a creep.
        var way = GiveWayTo(position, move, passers);
        if (way.Yield != Yield.None && way.Patient || _keepsPace && speed * top < GiveWay.Moving)
        {
            _stuck.Pause();
            return AiSquads.Unity(way.Move);
        }

        // A tank's turn counts as progress: it pivots in place (P_TankMoveController.HandleControllerMovement).
        if (_stuck.Check(Time.time, position.x, position.y, top > 0f ? top * Mathf.Min(speed, 1f) : float.PositiveInfinity,
                _mover is P_TankMoveController ? _body.rotation : null))
            BackOff(move);
        return AiSquads.Unity(way.Move);
    }

    // How the vehicle moves about its place while it stands in a fight (Footwork): none for one that yields to another, stands
    // short of its place, keeps to cover or belongs to the rear block. It goes only where its hull fits and keeps its room from
    // its side's vehicles, with its target in sight, and never through its leader's line of fire.
    private Vector2 StepAbout(Vector2 position, Vector2? goal, bool hampered, List<Passer> passers)
    {
        if (_footwork == null)
            return Vector2.zero;
        if (!IsEngaged || _held || hampered || Rear || Footing is Footing.Cover or Footing.FallBack)
        {
            _footwork.Leave();
            return Vector2.zero;
        }

        var target = _target!;
        var lane = AiSquads.Of(this)?.LineOfFire;
        var place = goal ?? (ActingOn == AiOrder.Hold ? _navigator.Snap(HoldPosition) : SquadPlace);
        if (_footwork.Next(position, place, target.bounds.center, Open) is not { } to)
            return Vector2.zero;
        return (to - position).normalized * Throttle.Input(Tuning.Speed, squared: _mover is not P_WalkerMoveController);

        bool Open(Vector2 point) =>
            _navigator.Fits(position, point) && InSight(point, target) &&
            passers.All(passer => (AiSquads.Unity(passer.Position) - point).magnitude >= Reach + passer.Reach + passer.Margin) &&
            (lane is not { } line || !line.Holds(AiSquads.Numeric(point)) && !line.Holds(AiSquads.Numeric((position + point) / 2f)));
    }

    // A tank standing with nowhere to drive, give way or back off turns in place to bring its strongest narrow mount that
    // reaches the target to bear, or without a target in sight to face as its position does (Common's HullTurn); walkers aim
    // their body turret and wheeled vehicles turn only while moving.
    private Vector2 TurnToFire(Vector2 move)
    {
        if (_mover is not P_TankMoveController)
            return move;

        _narrowMounts.Clear();
        var standing = move == Vector2.zero && _yield == Yield.None && !IsBackingOff && Tuning.Speed > 0f;
        if (standing && IsEngaged && !HoldsFire)
        {
            var target = (Vector2)_target!.bounds.center;
            foreach (var weapon in _weapons)
                if (weapon.IsActive && weapon.Traverse(_gunner?.Ahead(weapon, _target) ?? target) is { } mount && weapon.Reaches(_target))
                    _narrowMounts.Add(mount);
        }
        else if (standing && !IsEngaged && PositionFacing is { } way)
        {
            _narrowMounts.Add(new NarrowMount(Vector2.SignedAngle(Facing, way), FacingSlack, 0f));
        }

        var steer = _hullTurn.Steer(standing, _narrowMounts, Tuning.FireConeDegrees);
        _turningToFire = steer != null && IsEngaged;
        return steer is { } angle ? (Vector2)(Quaternion.Euler(0f, 0f, angle) * Facing) : move;
    }

    // A player-side vehicle, whatever its order, keeps from driving into its side's vehicles and gives way to the player's
    // vehicle and to those that go first (Common's GiveWay.GoesFirst: squad members, then lower numbers), nearest first.
    // Vehicles of the enemy side drive through each other (the layer matrix), so they don't.
    private GiveWayStep GiveWayTo(Vector2 position, Vector2 move, List<Passer> passers)
    {
        if (Side != UnitSide.Player)
            return new GiveWayStep(AiSquads.Numeric(move), Yield.None, true);

        var at = AiSquads.Numeric(position);
        var step = _giveWay.Step(Time.time, at, AiSquads.Numeric(_body.linearVelocity), Reach, AiSquads.Numeric(move),
            passers.OrderBy(passer => System.Numerics.Vector2.DistanceSquared(passer.Position, at)),
            way => _navigator.InSight(position, position + AiSquads.Unity(way) * (Reach + GiveWay.Margin)),
            presses: ActingOn == AiOrder.Engage && (_target != null || Mark != null) && Footing != Footing.FallBack);
        _yield = step.Yield;
        return step;
    }

    // The way a vehicle that no longer gives way to those standing about it (GiveWay.PassesClose) steers to a point: round the
    // nearest of them, close by its hull.
    private Vector2 RoundStanding(Vector2 position, Vector2 to, List<Passer> passers)
    {
        var at = AiSquads.Numeric(position);
        var standing = _giveWay.PassesClose
            ? passers.Where(GiveWay.Stands).OrderBy(passer => System.Numerics.Vector2.Distance(passer.Position, at) - passer.Reach).ToList()
            : [];
        if (standing.Count == 0)
        {
            _pass.Forget();
            return to;
        }

        var nearest = standing[0];
        return AiSquads.Unity(_pass.Toward(at, AiSquads.Numeric(to), nearest.Position, Reach + nearest.Reach + 2f * GiveWay.Clearance,
            point => _navigator.Fits(position, AiSquads.Unity(point))));
    }

    private bool IsHeld(Vector2 place, Vector2 position, List<Passer> passers) =>
        GiveWay.Holds(AiSquads.Numeric(place), AiSquads.Numeric(position), Reach, Holders(place, passers));

    // The vehicles that may hold the goal: all but the player's when the goal is the place of a member of the player's squad,
    // in formation or in a position, outside the room kept from the player's hull, so the member drives round the standing
    // player to its place.
    private List<Passer> Holders(Vector2 goal, List<Passer> passers)
    {
        if (SquadPlace != goal && !TakesPosition || Leader == null || Leader.GetComponent<Rigidbody2D>() != PlayerUnit.Body() || PlayerHull.Passer() is not { } player ||
            System.Numerics.Vector2.Distance(player.Position, AiSquads.Numeric(goal)) < Reach + player.Reach + player.Margin)
            return passers;
        _holders.Clear();
        foreach (var passer in passers)
            if (passer.Position != player.Position)
                _holders.Add(passer);
        return _holders;
    }

    // The player's vehicle and the other player-side vehicles, for a player-side vehicle; none for the enemy side's. Vehicles
    // on Guard go last, and one of them at another vehicle's goal doesn't hold it: it drives off that one's way.
    private List<Passer> Passers()
    {
        if (Side != UnitSide.Player)
            return [];

        var passers = AiVehicles.OnSide(UnitSide.Player)
            .Where(other => other != this && !other.IsDestroyed && !other.IsStoodDown && other.gameObject.activeInHierarchy)
            .Select(other => new Passer(AiSquads.Numeric(other.Position), AiSquads.Numeric(other.Velocity), other.Reach,
                first: !other._steps && ((other.Guard != null) == (Guard != null) ? GiveWay.GoesFirst(other.Index, other.InSquad, Index, InSquad) : Guard != null),
                settled: other.IsArrived && !other.IsGoalHeld && (other._steps || other.Velocity.magnitude < GiveWay.Moving) && (Guard != null || other.Guard == null),
                held: other.IsGoalHeld && other.Velocity.magnitude < GiveWay.Moving && (Guard != null || other.Guard == null)))
            .ToList();
        if (PlayerHull.Passer() is { } player)
            passers.Add(player);
        return passers;
    }

    // A tank or wheeled vehicle whose way lies behind it reverses toward it (the controllers' HandleControllerMovement),
    // unless its tail is at an obstacle or a squad member has far to go: then it turns forward toward the way (Common's
    // ForwardTurn).
    private Vector2 TurnForward(Vector2 move, bool far)
    {
        var ahead = Facing;
        var way = Vector2.SignedAngle(ahead, move);
        var behind = Mathf.Abs(way) > Common.Driving.BackOff.ReverseAngle;
        var steer = _forwardTurn.Steer(way, behind && Blocked(ahead), behind && Blocked(-ahead), far);
        if (steer == way)
            return move;
        var turn = (Vector2)(Quaternion.Euler(0f, 0f, steer - way) * move);
        return far ? turn.normalized * Mathf.Max(turn.magnitude, ForwardTurn.Input) : turn;
    }

    private bool Blocked(Vector2 direction) => _navigator.Gap(_body.position, direction, BlockedGap) < BlockedGap;

    // Walkers step back from where they were heading; tanks drive along the way they face, and wheeled vehicles turn away
    // from what their nose or tail is at (Common's BackOff; they reverse past ReverseAngle, the move controllers'
    // HandleControllerMovement). The log has the first strikes on a way and a vehicle stuck for good.
    private void BackOff(Vector2 move)
    {
        var ahead = (Vector2)_body.transform.right;
        _backOff = _mover switch
        {
            P_WalkerMoveController => -move.normalized,
            P_WheeledMoveController => Quaternion.Euler(0f, 0f, Common.Driving.BackOff.Wheeled(Vector2.SignedAngle(ahead, move), _stuck.Strikes,
                Blocked(ahead), Blocked(-ahead))) * ahead,
            _ => Common.Driving.BackOff.Forward(Vector2.Angle(move, ahead), _stuck.Strikes) ? ahead : -ahead
        };
        _backOffUntil = Time.time + BackOffTime;
        _navigator.Drop();
        _navigator.Struck(_stuck.Strikes);
        if (_stuck.Strikes <= LoggedStrikes)
            AiVehicles.Logger.Info($"AI vehicle {name} is stuck at {Position.x:0.#},{Position.y:0.#} (strike {_stuck.Strikes}); backing off to path again");
        if (_stuckForGood.Strike(Position.x, Position.y))
            AiVehicles.Logger.Warn($"AI vehicle {name} is stuck for good at {Position.x:0.#},{Position.y:0.#}: " +
                                      $"{_stuckForGood.Strikes} strikes within {_stuckForGood.Radius:0.#} on its way to {(_goal is { } goal ? $"{goal.x:0.#},{goal.y:0.#}" : "nowhere")}");
    }

    // Strikes count toward one destination, so they and what they set off end when it is reached or changes, as does a
    // forward turn toward it.
    private void ClearStrikes()
    {
        _stuck.Reset();
        _stuckForGood.Reset();
        _navigator.ClearFallback();
        _forwardTurn.Reset();
    }

    // A squad member keeps its place in the formation (SquadPoint); any other follower, and a member without a spot in
    // reach or stuck on its way, follows the leader as before (LeaderPoint).
    private Vector2? FollowPoint(Vector2 position, bool hampered)
    {
        var leader = (Vector2)Leader!.position;
        if (_lastLeader is { } last && (leader - last).magnitude > GoalJump)
            GoalMoves++;
        _lastLeader = leader;
        FollowTime += Time.fixedDeltaTime;
        var squad = AiSquads.Of(this);
        if (squad == null)
            _slots = 0;
        else if (Rear)
            return RearPoint(position, leader, squad);
        else if (SquadPoint(position, leader, squad, hampered, out var goal))
            return goal;
        _spot = PlaceKept.None;
        _narrow.Reset();
        SquadPlace = SquadStation = null;
        _settled = false;
        return LeaderPoint(position, leader, Tuning.FollowDistance);
    }

    // The member's spot, snapped; none while it stands there. While the leader stands it stops within Arrived and drives again
    // once the place is ResumeDistance away, also when the leader sets off; while the leader moves it keeps pace with its
    // place. Once the leader stands still, near an opponent as soon as it stops, a member stays where that is good enough
    // (Common's SquadStay), and one in the leader's line of fire drives out of it. False without a spot in reach, and from two
    // stuck strikes until the leader moves on.
    private bool SquadPoint(Vector2 position, Vector2 leader, AiSquad squad, bool hampered, out Vector2? goal)
    {
        goal = null;
        var followDistance = Tuning.FollowDistance;
        var lead = squad.Lead;
        _slot = squad.Slots.PlaceOf(Index);
        _slots = squad.Active.Count;
        if (_stuck.Strikes >= StrikesBeforeLeader)
            _struckOutAt = lead.Moves;
        if (_slot < 0 || _struckOutAt == lead.Moves || SquadSpot(leader, squad, followDistance) is not { } spot)
            return false;

        var lane = squad.LineOfFire;
        var still = lane != null ? !lead.IsMoving : lead.IsStill(Time.time);
        var inLine = lane?.Holds(AiSquads.Numeric(position)) == true;
        var aside = still && inLine ? AsideOfFire(position, lane!.Value) : null;
        var place = aside ?? _navigator.Snap(spot);
        SquadPlace = place;
        SquadStation = spot;
        var off = (place - position).magnitude;
        _keepsPace = true;
        _leavesFire = aside != null;
        _settled = !_leavesFire && (off < Arrived && !lead.IsMoving || _settled && off <= ResumeDistance);
        var stays = _stay.Step(still, inLine, hampered, lane != null, (position - leader).magnitude, off, followDistance);
        if (_settled || stays)
        {
            _round.Forget();
            return true;
        }

        var way = RoundLeader(position, place, leader);
        goal = lead.IsMoving ? PacePoint(position, way, lead.Velocity) : way;
        return true;
    }

    // Where the vehicle gets out of the leader's line of fire; null when an obstacle is in the way there.
    private Vector2? AsideOfFire(Vector2 position, FireLane lane)
    {
        var aside = AiSquads.Unity(SquadStay.Aside(AiSquads.Numeric(position), lane, Tuning.FollowDistance));
        return _navigator.Fits(position, aside) ? _navigator.Nearest(aside) : null;
    }

    // The point the vehicle holds, or the way to its place in a position or by its ward, round the ward's or the leader's
    // vehicle when that is near; null while it stands at that place (Common's PlaceReached). While its ward drives a vehicle
    // keeps pace with its place.
    private Vector2? HoldPoint(Vector2 position)
    {
        var place = _navigator.Snap(HoldPosition);
        if (!TakesPosition)
            return place;
        SquadPlace = null;
        if (Guard is { IsMoving: true } guard)
        {
            _settled = false;
            _keepsPace = true;
            SquadPlace = place;
            return PacePoint(position, RoundWard(position, place) ?? place, guard.Velocity);
        }

        var way = place - position;
        _settled = PlaceReached.Holds(way.magnitude, Vector2.SignedAngle(Facing, way), _settled, _mover is not P_WheeledMoveController);
        if (_settled)
            return null;
        if (RoundWard(position, place) is { } round)
            return round;
        return Leader != null && ((Vector2)Leader.position - position).magnitude < RoundNear ? RoundLeader(position, place, Leader.position) : place;
    }

    // The way to a place round the unit the vehicle guards; null for a site and while that unit isn't near.
    private Vector2? RoundWard(Vector2 position, Vector2 place) =>
        Guard is { Drives: true } guard && (guard.At - position).magnitude < RoundNear ? Round(position, place, guard.At, Reach + guard.Reach + GiveWay.Margin) : null;

    /// <summary>Adds where the vehicle is and its way ahead: what is left of its path, then straight on for <paramref name="length" />.</summary>
    internal void WayAhead(List<System.Numerics.Vector2> way, float length)
    {
        way.Add(AiSquads.Numeric(Position));
        _navigator.Ahead(way, length);
        var last = AiSquads.Unity(way[^1]);
        var on = last - AiSquads.Unity(way[Mathf.Max(way.Count - 2, 0)]);
        way.Add(AiSquads.Numeric(last + (on.sqrMagnitude > 0.01f ? on.normalized : Facing) * length));
    }

    private Vector2 RoundLeader(Vector2 position, Vector2 place, Vector2 leader) =>
        PlayerHull.Passer() is not { } player || PlayerUnit.Body()!.transform != Leader ? place : Round(position, place, leader, Reach + player.Reach + player.Margin);

    // As far off as the place, the way to it round the room (kept) from a vehicle at a point, a berth outside it so a vehicle
    // that faces that one backs away as it turns: the place itself where that room isn't in the way.
    private Vector2 Round(Vector2 position, Vector2 place, Vector2 at, float kept)
    {
        var room = Mathf.Min(kept + Berth, Mathf.Max(kept, (place - at).magnitude - 0.5f));
        var (from, to, centre) = (AiSquads.Numeric(position), AiSquads.Numeric(place), AiSquads.Numeric(at));
        var via = AiSquads.Unity(_round.Toward(from, to, centre, room, point => _navigator.Fits(position, AiSquads.Unity(point))));
        if (via == place)
            return place;
        var far = position + (via - position).normalized * RoundWay.Length(from, to, centre, room);
        return _navigator.Nearest(_navigator.Fits(position, far) ? far : via);
    }

    // Where a member drives to keep its place while the leader moves (Common's KeepPace), unless an obstacle stands before it.
    private Vector2 PacePoint(Vector2 position, Vector2 place, System.Numerics.Vector2 velocity)
    {
        var ahead = AiSquads.Unity(KeepPace.Ahead(AiSquads.Numeric(position), AiSquads.Numeric(place), velocity));
        if (ahead == position)
            return _navigator.InSight(position, place) ? position : place;
        return _navigator.InSight(place, ahead) && _navigator.InSight(position, ahead) ? _navigator.Nearest(ahead) : place;
    }

    // A vehicle of the rear block goes where the squad's block has it go (AiSquad.RearGoal, Common's RearBlock): its place,
    // moved out of the player's fire lane while the squad engages; halted behind the engaging squad; or off the track of the
    // leader coming at it. It stops within Arrived and drives again once the point is ResumeDistance away. Neither halted nor
    // aside, without its place in reach, and from two stuck strikes until the leader moves on, it follows the one ahead of it
    // (SquadRear.Behind, AiSquad.Ahead).
    private Vector2? RearPoint(Vector2 position, Vector2 leader, AiSquad squad)
    {
        _slot = squad.RearSlots.PlaceOf(Index);
        _slots = squad.Rear.Count;
        var goal = squad.RearGoal(Index);
        _halted = goal.Halted;
        _aside = goal.Aside;
        if (_stuck.Strikes >= StrikesBeforeLeader)
            _struckOutAt = squad.Lead.Moves;
        var spot = _slot < 0 ? null : RearSpot(leader, squad);
        if (goal.Aside)
            return RearStation(position, MakeWayPoint(position, goal));
        if (goal.Halted)
            return RearStation(position, goal.Point is { } point ? AiSquads.Unity(point) : null);
        if (spot == null || _struckOutAt == squad.Lead.Moves)
        {
            _spot = PlaceKept.None;
            var (ahead, distance) = squad.Ahead(_slot);
            var at = AiSquads.Numeric(position);
            var to = SquadRear.Behind(AiSquads.Numeric(ahead), at, distance,
                (from, point) => _navigator.InSight(AiSquads.Unity(from), AiSquads.Unity(point)));
            RearStation(position, null);
            return to == at ? null : _navigator.Snap(AiSquads.Unity(to));
        }

        return RearStation(position, goal.Point is { } place ? AiSquads.Unity(place) : spot);
    }

    // The node of the vehicle's grid nearest the point beside the leader's track, when it is in sight and nearer that point
    // than the vehicle stands, so that in a narrow way the vehicle draws to its side as far as the walls let it; else none.
    private Vector2? MakeWayPoint(Vector2 position, RearGoal goal)
    {
        if (goal.Point is not { } point)
            return null;
        var aside = AiSquads.Unity(point);
        var node = _navigator.Snap(aside);
        return (node - aside).magnitude < (position - aside).magnitude && _navigator.InSight(position, node) ? node : null;
    }

    // Drives to the point, snapped, until within Arrived of it, and again once it is ResumeDistance away; stands for none.
    private Vector2? RearStation(Vector2 position, Vector2? point)
    {
        if (point is not { } to)
        {
            SquadPlace = SquadStation = null;
            _settled = false;
            return null;
        }

        var place = _navigator.Snap(to);
        SquadPlace = SquadStation = place;
        var off = (place - position).magnitude;
        _settled = off < Arrived || _settled && off <= ResumeDistance;
        return _settled ? null : place;
    }

    // The vehicle's place in the rear block, or in its file while the block files; null when it is out of reach. Reach is
    // checked every SpotInterval as for a member (SquadSpot), and a place of the block out of reach while the leader moves
    // has the block file.
    private Vector2? RearSpot(Vector2 leader, AiSquad squad)
    {
        var files = squad.RearSlots.Files;
        var block = squad.RearPlace(_slot, false);
        var spot = files ? squad.RearPlace(_slot, true) : block;
        if (Time.time >= _nextSpotCheck)
        {
            _nextSpotCheck = Time.time + SpotInterval;
            var blockInReach = InReach(leader, block, squad.RearDistance);
            if (!blockInReach && !squad.Lead.IsStill(Time.time))
                squad.RearSlots.Narrow(Time.time);
            _spot = !files ? blockInReach ? PlaceKept.Slot : PlaceKept.None : InReach(leader, spot, squad.RearDistance) ? PlaceKept.File : PlaceKept.None;
        }

        return _spot == PlaceKept.None ? null : spot;
    }

    // The member's slot in the squad's arc, or its place in the file (Common's NarrowWay), moved to stand spread from the
    // others (kept while the leader stands still); null when neither is in reach. Reach is checked every SpotInterval. A place
    // is in reach when the vehicle's hull fits along the straight way from the leader to it and, snapped to the vehicle's
    // grid, it is still half the follow distance from the leader (a place by a wall snaps toward it).
    private Vector2? SquadSpot(Vector2 leader, AiSquad squad, float distance)
    {
        var at = AiSquads.Numeric(leader);
        var slot = AiSquads.Unity(SquadFormation.Slot(at, squad.Front.Facing, _slot, distance));
        var file = squad.FilePlace(Index);
        if (Time.time >= _nextSpotCheck)
        {
            _nextSpotCheck = Time.time + SpotInterval;
            var still = squad.Lead.IsStill(Time.time);
            _spot = _narrow.Choose(Time.time, InReach(leader, slot, distance), InReach(leader, file, distance), still);
            if (_spot == PlaceKept.None)
                _spread = Vector2.zero;
            else if (!still || !_spreadKept)
                _spread = Spread(leader, Spot(), squad, distance) - Spot();
            _spreadKept = _spot != PlaceKept.None && still;
        }

        return _spot == PlaceKept.None ? null : Spot() + _spread;

        Vector2 Spot() => _spot == PlaceKept.File ? file : slot;
    }

    // The spot moved to stand spread from the members with a lower number and the player (Common's SquadSpread), to a point
    // in sight of it and in reach.
    private Vector2 Spread(Vector2 leader, Vector2 spot, AiSquad squad, float distance)
    {
        var others = squad.Active.Where(member => member.Index < Index && member.SquadStation != null).Select(member => AiSquads.Numeric(member.SquadStation!.Value)).ToList();
        var player = PlayerUnit.Body();
        if (player != null)
            others.Add(AiSquads.Numeric(player.position));
        return AiSquads.Unity(SquadSpread.Place(AiSquads.Numeric(spot), AiSquads.Numeric(leader), others, distance * SpreadSpacing,
            point => _navigator.InSight(spot, AiSquads.Unity(point)) && InReach(leader, AiSquads.Unity(point), distance)));
    }

    private bool InReach(Vector2 leader, Vector2 place, float distance) =>
        _navigator.Fits(leader, place) && (_navigator.Nearest(place) - leader).magnitude >= distance * 0.5f;

    // The point at the follow distance on the vehicle's side of the leader, or the leader itself when an obstacle stands
    // between the leader and that point or the vehicle got stuck twice on the way; none while the vehicle is within reach
    // and in sight of the leader, or within half the follow distance of it. Sight is blocked by props as well as walls (both
    // on Default), so the half distance keeps a vehicle that has a prop between it and the leader from closing in on it.
    private Vector2? LeaderPoint(Vector2 position, Vector2 leader, float distance)
    {
        var away = position - leader;
        if (away.magnitude <= distance * 0.5f || away.magnitude <= distance * 1.3f && _navigator.InSight(position, leader))
            return null;
        var point = leader + away.normalized * distance;
        return _navigator.Snap(_stuck.Strikes >= StrikesBeforeLeader || !_navigator.InSight(leader, point) ? leader : point);
    }

    // The member's spot in its squad's engaging arc (AiSquad.EngageSpot), or the place its Tactics attacks its target in sight
    // from; null outside a squad or without a spot.
    private Vector2? SquadEngageSpot()
    {
        if (AiSquads.Of(this) is not { } squad || squad.EngageSpot(this) is not { } spot)
            return null;
        if (_tactician == null || !_targetVisible || Footing != Footing.Ordered)
            return spot;
        var most = Stance == MercHavoc.Common.Orders.Stance.Aggressive ? Tuning.EngageDistance : Tuning.DetectionRadius - FightSlack;
        var others = squad.Active.Where(other => other != this).ToList();
        return _tactician.PlaceFor(_target!, TargetAt, spot, most, _weapons.Where(weapon => weapon.IsActive).Select(weapon => weapon.Range).ToList(), Usable);

        bool Usable(Vector2 point) =>
            squad.Lane is not { } lane || !lane.Holds(AiSquads.Numeric(point)) && !lane.Crosses(AiSquads.Numeric(Position), AiSquads.Numeric(point))
                ? others.All(other => ((other._goal ?? other.Position) - point).magnitude >= Reach + other.Reach + GiveWay.Margin) && AttackSpot(point, TargetAt) && SeesAround(point, TargetAt)
                : false;
    }

    /// <summary>
    ///     True when the vehicle can fire on <paramref name="target" /> from <paramref name="point" />: its grid has a node
    ///     within <see cref="Arrived" /> of the point and the target is in sight from that node.
    /// </summary>
    internal bool FiringSpot(Vector2 point, Collider2D target)
    {
        var place = _navigator.Snap(point);
        return (place - point).magnitude < Arrived && InSight(place, target);
    }

    /// <summary>
    ///     True when the vehicle can drive to <paramref name="point" /> and has <paramref name="at" /> in sight from the node of its
    ///     grid within <see cref="Arrived" /> of the point.
    /// </summary>
    internal bool AttackSpot(Vector2 point, Vector2 at) =>
        _navigator.Reaches(_body.position, point, Arrived) && MarkedOpponent.IsClear(_navigator.Nearest(point), at);

    /// <summary>
    ///     True when the vehicle has <paramref name="at" /> in sight not only from the node of its grid nearest
    ///     <paramref name="point" /> but also from <see cref="SightRoom" /> to either side of it, so that stopping near it is enough.
    /// </summary>
    internal bool SeesAround(Vector2 point, Vector2 at)
    {
        var place = _navigator.Nearest(point);
        var aside = Vector2.Perpendicular((at - place).normalized) * SightRoom;
        return MarkedOpponent.IsClear(place + aside, at) && MarkedOpponent.IsClear(place - aside, at);
    }

    /// <summary>True for a vehicle that stands where it attacks from with terrain between it and <paramref name="at" />.</summary>
    internal bool StandsBlind(Vector2 at) => _arrived && ActingOn == AiOrder.Engage && !MarkedOpponent.IsClear(Position, at);

    // Where a vehicle on a Focus Fire or Flank order drives: its place in the arc round the opponent, on Flank round the
    // player's fire lane (Common's FlankWay) where the ground lets it. Without such a place it closes in on where the opponent
    // was last seen on Focus Fire; null on Flank.
    private Vector2? MarkGoal(Vector2 position)
    {
        if (Mark is not { } mark || Footing == Footing.FallBack)
            return null;
        var squad = AiSquads.Of(this);
        if (squad?.EngageSpot(this) is not { } spot)
            return mark.IsFlanked ? null
                : (mark.At - position).magnitude < Tuning.EngageDistance && MarkedOpponent.IsClear(position, mark.At) ? position : _navigator.Snap(mark.At);
        var place = _navigator.Snap(spot);
        AttackPlace = place;
        if (!mark.IsFlanked || squad.Lane is not { } lane)
            return place;
        var to = AiSquads.Numeric(place);
        var way = FlankWay.Next(AiSquads.Numeric(position), to, lane, Reach + PlayerHull.Margin, Tuning.EngageDistance);
        return way != to && _navigator.Reaches(position, AiSquads.Unity(way), Arrived) ? _navigator.Nearest(AiSquads.Unity(way)) : place;
    }

    private Vector2? EngagePoint(Vector2 position)
    {
        if (Footing == Footing.FallBack)
            return null;
        var target = TargetAt;
        var distance = Tuning.EngageDistance;
        if (!_targetVisible || (target - position).magnitude >= distance)
            return target;
        return Footing == Footing.StandOff ? AwayPoint(position, target, distance) : AsidePoint(position, target);
    }

    // Straight back from an opponent that came nearer than the distance to fight at; null while it is about there, and with
    // something in the way.
    private Vector2? AwayPoint(Vector2 position, Vector2 target, float distance)
    {
        if ((target - position).magnitude >= distance - StandOffSlack)
            return null;
        var away = target + (position - target).normalized * distance;
        return _navigator.InSight(position, away) ? away : null;
    }

    // Where a vehicle in cover or falling back stands (CoverSpot), which then keeps no place in its squad's formation; null for
    // any other vehicle, and without such ground, when it stands where its order has it.
    private Vector2? StanceGoal(Vector2 position)
    {
        if (Footing is not (Footing.Cover or Footing.FallBack))
            return null;
        if (Time.time >= _nextCover)
        {
            _nextCover = Time.time + CoverInterval;
            _coverSpot = CoverSpot(position);
        }

        if (_coverSpot is not { } spot)
            return null;
        LeavePlace();
        return _navigator.Snap(spot);
    }

    // Gives up the vehicle's place in its squad's formation.
    private void LeavePlace()
    {
        _spot = PlaceKept.None;
        _narrow.Reset();
        SquadPlace = SquadStation = null;
        _settled = false;
        _stay.Reset();
    }

    // The ground (Common's CoverGround) round the leader, the point it holds, or where it was when it was hit hard while it
    // attacked, that it reaches by a straight way and no other vehicle of its side is on or heading for.
    private Vector2? CoverSpot(Vector2 position)
    {
        var fallsBack = Footing == Footing.FallBack;
        var tuning = Tuning;
        var byLeader = Order == AiOrder.Follow && Leader != null;
        var (place, clear, leash) = Order == AiOrder.Hold ? (HoldPosition, 0f, fallsBack ? HoldFallBackLeash : HoldLeash)
            : byLeader ? (Place, tuning.FollowDistance * SpreadSpacing, tuning.FollowDistance * LeaderLeash)
            : (_struckAt, 0f, FallBackLeash);
        var search = new CoverSearch(AiSquads.Numeric(place), clear, leash, AiSquads.Numeric(position), AiSquads.Numeric(_threatAt));
        var others = AiVehicles.OnSide(Side).Where(other => other != this && !other.IsDestroyed && !other.IsStoodDown).ToList();
        var spot = fallsBack
            ? _cover.FallBack(search, Free, InThreatsSight)
            : _cover.Cover(search, tuning.EngageDistance, AiSquads.OpponentLane(_threatAt, Side, Reach, other => other == this), Free, InThreatsSight);
        return spot is { } found ? AiSquads.Unity(found) : null;

        bool Free(System.Numerics.Vector2 at)
        {
            var point = AiSquads.Unity(at);
            var node = _navigator.Nearest(point);
            return (node - point).magnitude < Arrived && _navigator.InSight(position, node) &&
                   others.All(other => ((other._goal ?? other.Position) - point).magnitude >= Reach + other.Reach + GiveWay.Margin);
        }

        bool InThreatsSight(System.Numerics.Vector2 at) => Physics2D.Linecast(AiSquads.Unity(at), _threatAt, 1 << TerrainLayer).collider == null;
    }

    private void LeaveCover()
    {
        _cover.Reset();
        _coverSpot = null;
        _nextCover = 0f;
    }

    // Where the vehicle makes room for its side's vehicles with a lower number; null while it stands clear of them.
    private Vector2? AsidePoint(Vector2 position, Vector2 target)
    {
        var spacing = Tuning.EngageSpacing;
        if (spacing <= 0f)
            return null;
        var others = AiVehicles.OnSide(Side)
            .Where(other => other.Index < Index && !other.IsDestroyed && !other.IsStoodDown)
            .Select(other => AiSquads.Numeric(other.Position));
        var aside = _line.Aside(AiSquads.Numeric(position), AiSquads.Numeric(target), others, spacing, Index % 2 == 0,
            point => FiringPlace(position, AiSquads.Unity(point)) is { } place ? AiSquads.Numeric(place) : null);
        return aside is { } found ? AiSquads.Unity(found) : null;
    }

    // Where the vehicle can stand by a point, far enough to drive to, with a straight way there and the target in sight from
    // it; null for nowhere.
    private Vector2? FiringPlace(Vector2 position, Vector2 point)
    {
        var place = _navigator.Snap(point);
        return (place - position).magnitude >= Arrived && _navigator.InSight(position, place) && InSight(place, _target!) ? place : null;
    }

    private void OnDamaged()
    {
        HitsTaken++;
        _footwork?.Hit();
        AiVehicles.OnDamaged(this);
    }

    // The vehicle's death effects hang off its own OnPlayerDeath component, whose subscription to
    // PlayerHealthManager.OnPlayerDeath the guards refuse; they are raised here instead. Nothing on this path reaches
    // PlayerHealthManager: the stripped PlayerHealthHandler was its only bridge.
    private void Die()
    {
        if (IsDestroyed)
            return;
        IsDestroyed = true;
        foreach (var effects in GetComponentsInChildren<OnPlayerDeath>())
            effects.OnPlayerDeathEvent?.Invoke();
        Disarm();
        AiVehicles.Logger.Info($"AI vehicle {name} ({Side} side) was destroyed");
        AiVehicles.OnDestroyed(this);
    }

    // Stops the vehicle, its weapons and its mounted turrets and disables its hitboxes, section hitboxes included: both sides
    // pick targets by layer, so a vehicle left with hitboxes on its side's layer would keep drawing fire and taking hits.
    private void Disarm()
    {
        _mover.MoveVector = Vector2.zero;
        foreach (var weapon in _weapons.Where(w => w.Handler != null))
            weapon.Handler.enabled = false;
        foreach (var turret in _mounted.Where(t => t != null))
            turret.enabled = false;
        var own = Side.Layer();
        foreach (var hitbox in GetComponentsInChildren<Collider2D>().Where(c => c.gameObject.layer == own))
            hitbox.enabled = false;
    }

    private void OnDestroy()
    {
        AiVehicles.Release(transform, _detached);
        if (_templates != null)
            Destroy(_templates.gameObject);
        _pointer?.Destroy();
        if (Loadout != null)
            Destroy(Loadout);
    }

    // The vehicle's place in the squad or its rear block, what it keeps (the arc or block, the file, or the leader or the one
    // ahead).
    private string Squad()
    {
        if (_slots == 0 || Rear && ActingOn != AiOrder.Follow)
            return "no squad slot";
        var goal = _goal is { } g ? $"{g.x:0.#},{g.y:0.#}" : "none";
        if (Rear)
            return $"rear place {_slot + 1}/{_slots} ({(_spot == PlaceKept.None ? "ahead" : _spot == PlaceKept.Slot ? "block" : "file")}), goal {goal}" +
                   $"{(_halted ? " (halted)" : _aside ? " (aside)" : "")}{(_settled ? " (settled)" : "")}";
        var spot = _spot == PlaceKept.None ? "leader" : _spot == PlaceKept.Slot ? "arc" : "file";
        return $"squad slot {_slot + 1}/{_slots} ({spot}), goal {goal}{(_settled ? " (settled)" : "")}";
    }

    /// <summary>How the weapons the vehicle has left stand to its target; empty without a target.</summary>
    public IReadOnlyList<WeaponBearing> WeaponBearings() =>
        _target == null
            ? []
            : _weapons.Where(weapon => weapon.IsActive)
                .Select(weapon => weapon.BearingOn(_target, AimOf(weapon, _target), _body) with { Mount = weapon.Handler.WeaponId % WeaponIdOffset })
                .ToList();

    /// <summary>A line about the vehicle's side, order, position, health, target and shots, for the debug channel.</summary>
    public string Describe()
    {
        var status = Status;
        var leader = Leader == null ? "none" : $"{((Vector2)Leader.position - Position).magnitude:0.#} (at {Leader.position.x:0.#},{Leader.position.y:0.#})";
        var target = _target == null ? "none" : $"{_target.name}{(_targetVisible ? " (visible)" : IsTargetOutOfSight ? " (last seen)" : "")} at {(TargetAt - Position).magnitude:0.#}";
        var weapons = string.Join(", ", _weapons.Select(w =>
            $"mount {w.Handler.WeaponId % WeaponIdOffset}{(w.IsActive ? "" : " (out)")}: {w.Shots} (reach {w.Stats.Reach:0.#}, damage {w.Stats.Damage:0.#}/s)"));
        return $"[{Index}] {name} ({Side} side): {State}{(Stance is { } stance ? $", {stance} ({Footing})" : "")}, active {gameObject.activeSelf}, pos {Position.x:0.#},{Position.y:0.#}, " +
               $"speed {_body.linearVelocity.magnitude:0.#}, leader distance {leader}, " +
               $"health {status.Health:0.#}/{status.MaxHealth:0.#} armor {status.Armor:0.#}/{status.MaxArmor:0.#} " +
               $"shield {status.Shield:0.#}/{status.MaxShield:0.#}, damage x{DamageFactor:0.###}, target {target}, engages at {Tuning.EngageDistance:0.#}, drives at x{Tuning.Speed:0.##} of {TopSpeed:0.#}, hits taken {HitsTaken}, " +
               $"path on {_navigator.Describe()}, {(AttackPlace is { } attack ? $"attacks from {attack.x:0.#},{attack.y:0.#}, " : "")}{(Guard != null ? $"guards from {HoldPosition.x:0.#},{HoldPosition.y:0.#}, " : "")}stuck strikes {_stuck.Strikes}, giving way {_yield}{(_held ? ", goal held" : "")}, goal moves {GoalMoves} in {FollowTime:0}s following, {Squad()}{(HoldsFire ? ", holding fire" : "")}{(_turningToFire ? ", turning to fire" : "")}, shots {weapons}" +
               (_mounted.Count > 0 ? $"{(_weapons.Length > 0 ? ", " : "")}{_mounted.Count} mounted turret(s): {_turretShots}" : "");
    }
}
