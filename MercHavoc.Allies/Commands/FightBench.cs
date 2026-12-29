using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;
using MercHavoc.Common.Commands;
using ManagerData;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies.Commands;

/// <summary>
///     Measures how a squad fights on an order and in a stance, for `pathing bench fight`: the player stands at a point aiming
///     at the first of a few foes that hold a point, invulnerable, and a squad spawned beside the player is given the order
///     (Engage without one) and the stance. The foes deal next to no damage and can't hurt the squad, unless the run names the
///     factor on their damage. Per member it counts the seconds its centre is within its reach and a margin of the player's
///     fire cone (`Cone` degrees either side of the line from the player to the aim), past the player's hull and short of the
///     aim, and once the order is given its mean distance from the nearest foe and from the player, the least gap between its hull and the player's, the share of the fight in
///     which it has a foe in sight and in which it also fired within the last <see cref="FiringGap" /> seconds, its way there
///     included, the seconds it falls back, those it is near its place without its target in sight though the place has it in
///     sight, those it gives way (and the longest time on end of both), its shots, the health and armor it lost and when it was
///     destroyed. On `flank` the squad
///     flanks the first foe. On every order it tells when each member first fires with that foe in sight from its flank (as the
///     foe sees it, <see cref="FlankDegrees" /> or more round from the player), counted from the order, and for how many seconds
///     it is there with it in sight. On `focusfire` the squad attacks the first foe; with `mortal` foes can be destroyed, and
///     it tells when the first one was, counted from the order, and what the squad had lost by then. With a `ward`, an unarmed
///     vehicle that stands at a point and can be hurt, it tells what that one lost; on `guard` the squad guards it.
/// </summary>
internal sealed class FightBench : MonoBehaviour
{
    public const string Usage = "fight <chassis> <n> <px> <py> <fx> <fy> <foe chassis> <foes> <seconds> [follow|engage|hold|flank|focusfire|guard] [stance|none] [foe damage factor] [mortal] [ward:<chassis>:<x>:<y>]";

    private const string Mortal = "mortal";
    private const string WardOption = "ward:";

    private const float FlankDegrees = 45f;
    private const float LaneMargin = 1f;
    private const float Cone = 6f;
    internal const float FoeDamage = 0.01f;
    private const float FoeSpacing = 8f;
    private const float StartDelay = 1.5f;
    private const float PlayerContact = 5f;
    private const float FiringGap = 2f;
    private const int ZoomSteps = 10;

    private static FightBench? _instance;

    private readonly List<Member> _members = [];
    private readonly List<AiVehicle> _foes = [];
    private Rigidbody2D _player = null!;
    private P_MoveController? _playerMover;
    private Vector2 _at;
    private string _mode = "";
    private float _started;
    private float _seconds;
    private float _nextClear;
    private OrderKind _order = OrderKind.Engage;
    private float _givenAt;
    private Stance? _stance;
    private bool _given;
    private bool _mortal;
    private AiVehicle? _ward;
    private float _wardLost;
    private float? _wardDestroyedAt;
    private float? _firstFoeAt;
    private float _lostByThen;

    /// <summary>True while a fight bench runs.</summary>
    public static bool Running => _instance != null;

    /// <summary>Starts a fight bench from the `pathing bench fight` arguments, without the verb.</summary>
    public static string Start(IReadOnlyList<string> args)
    {
        var mortal = args.Contains(Mortal);
        var ward = args.FirstOrDefault(arg => arg.StartsWith(WardOption, StringComparison.Ordinal))?.Split(':');
        args = args.Where(arg => arg != Mortal && !arg.StartsWith(WardOption, StringComparison.Ordinal)).ToList();
        if (args.Count < 10)
            throw new CommandException($"Usage: pathing bench {Usage}");
        Stop();
        var chassis = args[1].Replace('_', ' ');
        var foeChassis = args[7].Replace('_', ' ');
        SideCommand.FindVehicle(chassis);
        SideCommand.FindVehicle(foeChassis);
        var order = OrderKind.Engage;
        if (args.Count > 10 && (!Enum.TryParse(args[10], true, out order) || order == OrderKind.TakePosition) || order == OrderKind.Guard && ward == null || ward is { Length: not 4 })
            throw new CommandException($"Usage: pathing bench {Usage}");
        var stance = args.Count > 11 ? SideCommand.StanceNamed(args[11]) : null;
        float? foeDamage = args.Count > 12 ? Float(args[12]) : null;
        var host = new GameObject("MercHavoc fight bench") { hideFlags = HideFlags.HideAndDontSave };
        _instance = host.AddComponent<FightBench>();
        _instance._order = order;
        _instance._stance = stance;
        _instance._mortal = mortal;
        if (ward != null)
            _instance._ward = SpawnWard(ward[1].Replace('_', ' '), new Vector2(Float(ward[2]), Float(ward[3])));
        _instance.Begin(chassis, Int(args[2]), new Vector2(Float(args[3]), Float(args[4])), new Vector2(Float(args[5]), Float(args[6])),
            foeChassis, Int(args[8]), Float(args[9]), foeDamage);
        return $"{chassis} on {order} against {foeChassis}";
    }

    /// <summary>The report of the running bench.</summary>
    public static string Report() => _instance == null ? "No bench running" : _instance.Describe();

    /// <summary>Stops the running bench and removes its vehicles.</summary>
    public static void Stop()
    {
        if (_instance == null)
            return;
        foreach (var vehicle in _instance._members.Select(m => m.Vehicle).Concat(_instance._foes).Where(v => v != null))
            Destroy(vehicle.gameObject);
        if (_instance._ward != null)
            Destroy(_instance._ward.gameObject);
        PlayerAim.Pin(null);
        Destroy(_instance.gameObject);
        _instance = null;
    }

    private void Begin(string chassis, int count, Vector2 at, Vector2 foesAt, string foeChassis, int foes, float seconds, float? foeDamage)
    {
        _mode = $"fight {chassis} x{count} on {_order} ({_stance?.ToString() ?? "no stance"}) against {foeChassis} x{foes}{(foeDamage is { } dealt ? $" dealing x{dealt:0.##}" : "")}";
        _seconds = seconds;
        _started = Time.time;
        _at = at;
        _player = PlayerUnit.Body()!;
        _player.position = at;
        _player.linearVelocity = Vector2.zero;
        _playerMover = _player.transform.root.GetComponentInChildren<P_MoveController>();
        ZoomOut();
        var across = Vector2.Perpendicular((foesAt - at).normalized);
        for (var i = 0; i < foes; i++)
            _foes.Add(SpawnFoe(foeChassis, foesAt + across * FoeSpacing * (i - (foes - 1) / 2f), foeDamage ?? FoeDamage));

        foreach (var foe in _foes)
            foe.Health.ToggleInvulnerable(!_mortal);

        var back = -(foesAt - at).normalized;
        for (var i = 0; i < count; i++)
        {
            var spot = at + back * 6f + across * (10f * i - 5f * (count - 1));
            var member = AiVehicles.Spawn(Loadout(chassis), AiVehicles.FreeSpotNear(spot), UnitSide.Player, _player.transform, $"bench {chassis}");
            member.Health.ToggleInvulnerable(foeDamage == null);
            _members.Add(new Member(member));
        }
    }

    // Raises the player's zoom input until the screen shows as much as it can, as a player's does who aims at foes ahead: a
    // squad knows what is on it (SquadEyes), and the camera follows the game's pointer rather than the pinned aim.
    private static void ZoomOut()
    {
        var zoom = (PlayerInputController.ZoomAction?)AccessTools.Field(typeof(PlayerInputController), nameof(PlayerInputController.OnZoom)).GetValue(null);
        for (var step = 0; step < ZoomSteps; step++)
            zoom?.Invoke(Vector2.down);
    }

    private static AiVehicle SpawnWard(string chassis, Vector2 at)
    {
        var ward = AiVehicles.Spawn(Loadout(chassis), AiVehicles.FreeSpotNear(at), UnitSide.Player, null, $"bench ward {chassis}");
        ward.HoldsFire = true;
        ward.Command(AiOrder.Hold);
        return ward;
    }

    /// <summary>Spawns an enemy vehicle near a point that holds it, invulnerable and dealing the part <paramref name="damage" /> of its damage.</summary>
    internal static AiVehicle SpawnFoe(string chassis, Vector2 at, float damage = FoeDamage)
    {
        var foe = AiVehicles.Spawn(Loadout(chassis), AiVehicles.FreeSpotNear(at), UnitSide.Enemy, null, $"bench foe {chassis}");
        foe.ScaleDamage(damage);
        foe.Health.ToggleInvulnerable(true);
        foe.Command(AiOrder.Hold);
        return foe;
    }

    private static PlayerLoadoutData Loadout(string chassis)
    {
        var loadout = Instantiate(AiVehicles.PlayerLoadout!);
        loadout.name = $"bench {chassis}";
        loadout.SelectedVehicleItem = SideCommand.FindVehicle(chassis);
        loadout.ClearAllModules();
        return loadout;
    }

    private bool Done => Time.time - _started >= _seconds;

    private void Update()
    {
        if (Time.time >= _nextClear)
        {
            _nextClear = Time.time + 2f;
            PathBench.ClearMap();
        }

        var aim = _foes.FirstOrDefault(f => f != null);
        if (aim == null || _player == null)
            return;
        PlayerAim.Pin(aim.Position);
        if (Done || Time.time - _started < StartDelay)
            return;
        if (!_given)
        {
            _given = true;
            _givenAt = Time.time;
            var order = _order switch
            {
                OrderKind.Flank => UnitOrder.Flank(new Target(aim)),
                OrderKind.FocusFire => UnitOrder.FocusFire(new Target(aim)),
                OrderKind.Guard => UnitOrder.Guard(new Target(_ward!)),
                OrderKind.Follow => UnitOrder.Follow,
                OrderKind.Hold => UnitOrder.Hold,
                _ => UnitOrder.Engage
            };
            foreach (var member in _members.Where(m => m.Vehicle != null))
            {
                member.Vehicle.Stance = _stance;
                member.Vehicle.Command(order);
            }
        }

        var from = _player.position;
        var to = aim.Position;
        var playerReach = PlayerHull.Passer()?.Reach ?? 1f;
        foreach (var member in _members.Where(m => m.Vehicle != null))
        {
            var status = member.Vehicle.Status;
            member.Lost = status.MaxHealth + status.MaxArmor - status.Health - status.Armor;
            var fired = member.Vehicle.Shots > member.Shots;
            member.Shots = member.Vehicle.Shots;
            if (status.Destroyed)
            {
                member.DestroyedAt ??= Time.time - _started;
                continue;
            }

            var p = member.Vehicle.Position;
            var nearest = _foes.Where(f => f != null).Min(f => (f.Position - p).magnitude);
            member.Time += Time.deltaTime;
            member.FromFoe += nearest * Time.deltaTime;
            member.FromPlayer += (from - p).magnitude * Time.deltaTime;
            member.PlayerGap = Mathf.Min(member.PlayerGap, (from - p).magnitude - member.Vehicle.Reach - playerReach);
            member.Nearest = Mathf.Min(member.Nearest, nearest);
            if (member.Vehicle.IsEngaged)
                member.Engaged += Time.deltaTime;
            if (member.Vehicle.Footing == Footing.FallBack)
                member.FellBack += Time.deltaTime;
            if (fired)
                member.FiredAt = Time.time;
            if (member.Vehicle.IsEngaged && member.FiredAt is { } firedAt && Time.time - firedAt < FiringGap)
                member.Firing += Time.deltaTime;
            member.Blind.Step(IsBlind(member.Vehicle), Time.deltaTime);
            member.Yielding.Step(member.Vehicle.GivingWay != Yield.None, Time.deltaTime);
            if (member.Vehicle.IsEngaged && Vector2.Angle(from - to, p - to) >= FlankDegrees)
            {
                member.OnFlank += Time.deltaTime;
                if (fired)
                    member.FlankAt ??= Time.time - _givenAt;
            }
            var line = to - from;
            var along = Vector2.Dot(p - from, line.normalized);
            var off = Mathf.Abs(Vector2.Dot(p - from, Vector2.Perpendicular(line.normalized)));
            if (along > playerReach && along < line.magnitude && off < member.Vehicle.Reach + LaneMargin + along * Mathf.Tan(Cone * Mathf.Deg2Rad))
                member.Lane += Time.deltaTime;
            member.Strikes = Mathf.Max(member.Strikes, member.Vehicle.StuckStrikes);
            var gap = _members.Where(o => o != member && o.Vehicle != null).Select(o => (o.Vehicle.Position - p).magnitude).DefaultIfEmpty(999f).Min();
            member.MinGap = Mathf.Min(member.MinGap, gap);
            if ((from - p).magnitude < PlayerContact + member.Vehicle.Reach)
                member.PlayerNear += Time.deltaTime;
            member.EndOff = Vector2.Dot(p - from, Vector2.Perpendicular(line.normalized));
            member.EndDistance = (to - p).magnitude;
        }

        if (_firstFoeAt == null && aim.Status.Destroyed)
            (_firstFoeAt, _lostByThen) = (Time.time - _givenAt, _members.Sum(m => m.Lost));
        if (_ward == null || _wardDestroyedAt != null)
            return;
        var condition = _ward.Status;
        _wardLost = condition.MaxHealth + condition.MaxArmor - condition.Health - condition.Armor;
        if (condition.Destroyed)
            _wardDestroyedAt = Time.time - _givenAt;
    }

    // True for a vehicle on the attack that is near the place it goes to and doesn't have its target in sight, though that place
    // has, whether it stands or drives.
    private static bool IsBlind(AiVehicle vehicle) =>
        vehicle is { ActingOn: AiOrder.Engage, Footing: not Footing.FallBack, IsEngaged: false, Goal: { } goal } && vehicle.EngageTarget != null &&
        (goal - vehicle.Position).magnitude <= AiVehicle.ResumeDistance && vehicle.AttackSpot(goal, vehicle.TargetAt);

    private void FixedUpdate() => HoldPlayer();

    private void LateUpdate() => HoldPlayer();

    private void HoldPlayer()
    {
        if (_playerMover != null)
            _playerMover.MoveVector = Vector2.zero;
    }

    private string Describe()
    {
        var report = new StringBuilder($"mode {_mode}, {(Time.time - _started) / 60f:0.0} min, player at {_at.x:0},{_at.y:0}, cone {Cone:0}, done {Done}\n");
        foreach (var m in _members)
        {
            report.Append(FormattableString.Invariant(
                $"[{(m.Vehicle == null ? -1 : m.Vehicle.Index)}] lane {m.Lane:0.0}s, end off {m.EndOff:0.0} distance {m.EndDistance:0.0}, min gap {m.MinGap:0.0}, by player {m.PlayerNear:0.0}s, flank at {Seconds(m.FlankAt)} for {m.OnFlank:0.0}s, strikes {m.Strikes}, {(m.Vehicle == null ? "gone" : $"{m.Vehicle.State} {m.Vehicle.Footing}")}, "));
            report.Append(FormattableString.Invariant(
                $"mean from foe {m.FromFoe / Mathf.Max(m.Time, 0.01f):0.0} (nearest {m.Nearest:0.0}) player {m.FromPlayer / Mathf.Max(m.Time, 0.01f):0.0} (least gap {m.PlayerGap:0.0}), sight {m.Share(m.Engaged):0}% firing {m.Share(m.Firing):0}% of {m.Time:0.0}s, fell back {m.FellBack:0.0}s, blind {m.Blind}, gave way {m.Yielding}, shots {m.Shots}, lost {m.Lost:0}{(m.DestroyedAt is { } at ? $", destroyed at {at:0.0}s" : "")}\n"));
        }

        var time = Mathf.Max(_members.Sum(m => m.Time), 0.01f);
        report.Append(FormattableString.Invariant(
            $"squad: from foe {_members.Sum(m => m.FromFoe) / time:0.0}, from player {_members.Sum(m => m.FromPlayer) / time:0.0}, sight {_members.Average(m => m.Share(m.Engaged)):0}% (least {_members.Min(m => m.Share(m.Engaged)):0}%), firing {_members.Average(m => m.Share(m.Firing)):0}% (least {_members.Min(m => m.Share(m.Firing)):0}%), fell back {_members.Sum(m => m.FellBack):0.0}s, shots {_members.Sum(m => m.Shots)}, lost {_members.Sum(m => m.Lost):0}, destroyed {_members.Count(m => m.DestroyedAt != null)}\n"));
        report.Append(FormattableString.Invariant($"fight lane total {_members.Sum(m => m.Lane):0.0}s"));
        if (_mortal)
            report.Append(FormattableString.Invariant($", first foe destroyed at {Seconds(_firstFoeAt)} with {_lostByThen:0} lost, {_foes.Count(f => f == null || f.IsDestroyed)} foes destroyed"));
        if (_ward != null || _wardLost > 0f)
            report.Append(FormattableString.Invariant($", ward lost {_wardLost:0}, destroyed at {Seconds(_wardDestroyedAt)}"));
        return report.ToString();
    }

    private static string Seconds(float? time) => time is { } at ? FormattableString.Invariant($"{at:0.0}s") : "never";

    private static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    private static float Float(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    // A foe or the ward as the target of an order.
    private sealed class Target(AiVehicle vehicle) : IOpponentTarget, IWardTarget
    {
        public bool Exists => vehicle != null && !vehicle.IsDestroyed;

        public System.Numerics.Vector2 Position => AiSquads.Numeric(vehicle.Position);

        public System.Numerics.Vector2 KnownAt => Position;

        public float Reach => vehicle.Reach;

        public bool Drives => true;

        public AiVehicle Vehicle => vehicle;

        public bool Has(Collider2D hitbox) => hitbox.transform.IsChildOf(vehicle.transform);
    }

    private sealed class Member(AiVehicle vehicle)
    {
        public readonly AiVehicle Vehicle = vehicle;
        public float Lane;
        public float MinGap = 999f;
        public float PlayerNear;
        public int Strikes;
        public float EndOff;
        public float EndDistance;
        public float Time;
        public float FromFoe;
        public float Nearest = 999f;
        public float FromPlayer;
        public float PlayerGap = 999f;
        public float Engaged;
        public float FellBack;
        public float OnFlank;
        public float? FlankAt;
        public int Shots;
        public float Lost;
        public float? DestroyedAt;
        public float Firing;
        public float? FiredAt;
        public readonly Spell Blind = new();
        public readonly Spell Yielding = new();

        /// <summary>A number of seconds as a percentage of the member's fight.</summary>
        public float Share(float seconds) => 100f * seconds / Mathf.Max(Time, 0.01f);
    }

    // How long something held, in all and at most on end.
    private sealed class Spell
    {
        private float _total;
        private float _longest;
        private float _current;

        public void Step(bool holds, float seconds)
        {
            _current = holds ? _current + seconds : 0f;
            _total += holds ? seconds : 0f;
            _longest = Mathf.Max(_longest, _current);
        }

        public override string ToString() => FormattableString.Invariant($"{_total:0.0}s (longest {_longest:0.0}s)");
    }
}
