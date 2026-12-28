using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MercHavoc.Common.Commands;
using ManagerData;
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
///     aim, and once the order is given its mean distance from the nearest foe and from the player, the seconds it has a foe
///     in sight and those it falls back, its shots, the health and armor it lost and when it was destroyed. On `flank` the squad
///     flanks the first foe. On every order it tells when each member first fires with that foe in sight from its flank (as the
///     foe sees it, <see cref="FlankDegrees" /> or more round from the player), counted from the order, and for how many seconds
///     it is there with it in sight.
/// </summary>
internal sealed class FightBench : MonoBehaviour
{
    public const string Usage = "fight <chassis> <n> <px> <py> <fx> <fy> <foe chassis> <foes> <seconds> [follow|engage|hold|flank] [stance|none] [foe damage factor]";

    private const float FlankDegrees = 45f;
    private const float LaneMargin = 1f;
    private const float Cone = 6f;
    internal const float FoeDamage = 0.01f;
    private const float FoeSpacing = 8f;
    private const float StartDelay = 1.5f;
    private const float PlayerContact = 5f;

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

    /// <summary>True while a fight bench runs.</summary>
    public static bool Running => _instance != null;

    /// <summary>Starts a fight bench from the `pathing bench fight` arguments, without the verb.</summary>
    public static string Start(IReadOnlyList<string> args)
    {
        if (args.Count < 10)
            throw new CommandException($"Usage: pathing bench {Usage}");
        Stop();
        var chassis = args[1].Replace('_', ' ');
        var foeChassis = args[7].Replace('_', ' ');
        SideCommand.FindVehicle(chassis);
        SideCommand.FindVehicle(foeChassis);
        var order = OrderKind.Engage;
        if (args.Count > 10 && (!Enum.TryParse(args[10], true, out order) || order is not (OrderKind.Follow or OrderKind.Engage or OrderKind.Hold or OrderKind.Flank)))
            throw new CommandException($"Usage: pathing bench {Usage}");
        var stance = args.Count > 11 ? SideCommand.StanceNamed(args[11]) : null;
        float? foeDamage = args.Count > 12 ? Float(args[12]) : null;
        var host = new GameObject("MercHavoc fight bench") { hideFlags = HideFlags.HideAndDontSave };
        _instance = host.AddComponent<FightBench>();
        _instance._order = order;
        _instance._stance = stance;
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
        var across = Vector2.Perpendicular((foesAt - at).normalized);
        for (var i = 0; i < foes; i++)
            _foes.Add(SpawnFoe(foeChassis, foesAt + across * FoeSpacing * (i - (foes - 1) / 2f), foeDamage ?? FoeDamage));

        var back = -(foesAt - at).normalized;
        for (var i = 0; i < count; i++)
        {
            var spot = at + back * 6f + across * (10f * i - 5f * (count - 1));
            var member = AiVehicles.Spawn(Loadout(chassis), AiVehicles.FreeSpotNear(spot), UnitSide.Player, _player.transform, $"bench {chassis}");
            member.Health.ToggleInvulnerable(foeDamage == null);
            _members.Add(new Member(member));
        }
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
                OrderKind.Flank => UnitOrder.Flank(new Foe(aim)),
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
            member.Nearest = Mathf.Min(member.Nearest, nearest);
            if (member.Vehicle.IsEngaged)
                member.Engaged += Time.deltaTime;
            if (member.Vehicle.Footing == Footing.FallBack)
                member.FellBack += Time.deltaTime;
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
    }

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
                $"mean from foe {m.FromFoe / Mathf.Max(m.Time, 0.01f):0.0} (nearest {m.Nearest:0.0}) player {m.FromPlayer / Mathf.Max(m.Time, 0.01f):0.0}, engaged {m.Engaged:0.0}s, fell back {m.FellBack:0.0}s, shots {m.Shots}, lost {m.Lost:0}{(m.DestroyedAt is { } at ? $", destroyed at {at:0.0}s" : "")}\n"));
        }

        var time = Mathf.Max(_members.Sum(m => m.Time), 0.01f);
        report.Append(FormattableString.Invariant(
            $"squad: from foe {_members.Sum(m => m.FromFoe) / time:0.0}, from player {_members.Sum(m => m.FromPlayer) / time:0.0}, engaged {_members.Sum(m => m.Engaged):0.0}s, fell back {_members.Sum(m => m.FellBack):0.0}s, shots {_members.Sum(m => m.Shots)}, lost {_members.Sum(m => m.Lost):0}, destroyed {_members.Count(m => m.DestroyedAt != null)}\n"));
        report.Append(FormattableString.Invariant($"fight lane total {_members.Sum(m => m.Lane):0.0}s"));
        return report.ToString();
    }

    private static string Seconds(float? time) => time is { } at ? FormattableString.Invariant($"{at:0.0}s") : "never";

    private static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    private static float Float(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    // A foe as the target of an order.
    private sealed class Foe(AiVehicle foe) : IOpponentTarget
    {
        public bool Exists => foe != null && !foe.IsDestroyed;

        public System.Numerics.Vector2 Position => AiSquads.Numeric(foe.Position);

        public bool Has(Collider2D hitbox) => hitbox.transform.IsChildOf(foe.transform);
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
        public float Engaged;
        public float FellBack;
        public float OnFlank;
        public float? FlankAt;
        public int Shots;
        public float Lost;
        public float? DestroyedAt;
    }
}
