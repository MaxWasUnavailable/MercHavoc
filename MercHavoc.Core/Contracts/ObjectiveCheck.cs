using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Contracts;

/// <summary>What the game mode reads from the mission for an active objective it added, once per frame.</summary>
/// <param name="DeltaSeconds">Mission time since the last update.</param>
/// <param name="PlayerDistance">
///     The distance from the player's unit to the objective's place, for objectives that have a place; null when either is
///     unknown or the objective has none. Recover: the distance to the delivery point once the cargo is carried.
/// </param>
public readonly record struct ObjectiveInput(double DeltaSeconds, double? PlayerDistance)
{
    /// <summary>Reach: true while an enemy unit is within the radius; only read by objectives that ask for a clear place.</summary>
    public bool Contested { get; init; }

    /// <summary>Work: the distance from the player's unit to each spot; null when it is unknown.</summary>
    public IReadOnlyList<double?> SpotDistances { get; init; } = [];

    /// <summary>Work: the spot the player's unit interacted with since the last update, or null.</summary>
    public int? WorkStarted { get; init; }

    /// <summary>Destroy and spare: the units of the contract's force it counts; null while they can't be counted yet.</summary>
    public TargetTally? Targets { get; init; }

    /// <summary>Recover: whether the player's unit has picked up the objective's cargo.</summary>
    public bool Carried { get; init; }

    /// <summary>Protect: the sites the objective protects.</summary>
    public int SitesTotal { get; init; }

    /// <summary>Protect: the sites destroyed so far.</summary>
    public int SitesLost { get; init; }

    /// <summary>Protect until cleared: true when the area is safe (<see cref="EnemyForce.AreaSafe" />).</summary>
    public bool AreaSafe { get; init; }

    /// <summary>
    ///     Protect until cleared: all the units of the contract's force (<see cref="TargetTally.Unfieldable" /> when it
    ///     fielded none and can't any more); null while they can't be counted yet.
    /// </summary>
    public TargetTally? Force { get; init; }

    /// <summary>Escort: the units home and lost so far; null while they aren't fielded yet.</summary>
    public EscortTally? Escorted { get; init; }

    /// <summary>Rest: the pieces of the objective it goes on with; null while they can't be counted yet.</summary>
    public PieceTally? Pieces { get; init; }

    /// <summary>Protect and spare: true once the mission is completed (its main objectives done).</summary>
    public bool MissionCompleted { get; init; }
}

/// <summary>Units of a contract's force that an objective counts (<see cref="ForceTargets.Tally" />).</summary>
/// <param name="Fielded">The units fielded so far.</param>
/// <param name="Destroyed">The units destroyed so far.</param>
/// <param name="Escaped">The units that got away so far.</param>
/// <param name="Unfieldable">
///     True when the units can't be counted any more: none was fielded and none can be, a spawn that fields them failed
///     (<see cref="ForceTargets.Unfieldable" />), or the force stopped being fielded after an error.
/// </param>
/// <param name="Coming">True while more of them can still be fielded.</param>
/// <param name="Missed">The units among those fielded that failed to spawn, so they can't be destroyed.</param>
public readonly record struct TargetTally(int Fielded, int Destroyed, int Escaped = 0, bool Unfieldable = false, bool Coming = false, int Missed = 0);

/// <summary>The units of an escort objective (<see cref="EscortTerms" />) that are home and those lost, units that failed to spawn among them.</summary>
public readonly record struct EscortTally(int Home, int Lost);

/// <summary>Where an objective the game mode added stands.</summary>
public enum ObjectiveCheckState
{
    /// <summary>Not decided yet.</summary>
    Active,

    /// <summary>Done.</summary>
    Completed,

    /// <summary>Failed for good.</summary>
    Failed
}

/// <summary>
///     The rules of an objective the game mode adds to a contract's mission (<see cref="ObjectiveSpec" />), fed with
///     <see cref="ObjectiveInput" /> while the objective is active: its state, the name the mission HUD shows and the HUD
///     counter (<see cref="Progress" /> of <see cref="Quota" />). One with a limit of its own (<see cref="ObjectiveSpec.Within" />)
///     fails once the limit has run out.
/// </summary>
public abstract class ObjectiveCheck
{
    private double _elapsed;

    private protected ObjectiveCheck(string label) => BaseLabel = label;

    /// <summary>Where it stands.</summary>
    public ObjectiveCheckState State { get; private set; }

    /// <summary>The objective's name on the mission HUD, with the time left of its limit, else of what it runs on.</summary>
    public string Label => Name + (Within is { } within ? Clock(within - _elapsed) : SecondsLeft is { } left ? Clock(left) : "") + Note;

    /// <summary>The counter's progress.</summary>
    public int Progress { get; private protected set; }

    /// <summary>The counter's total.</summary>
    public int Quota { get; private protected set; }

    private protected string BaseLabel { get; }

    /// <summary>The name without a time.</summary>
    private protected virtual string Name => BaseLabel;

    /// <summary>The time left of what it runs on, or null when it runs on none.</summary>
    private protected virtual double? SecondsLeft => null;

    /// <summary>What follows the name and time.</summary>
    private protected virtual string Note => "";

    private int? Within { get; set; }

    /// <summary>
    ///     The check for <paramref name="objective" />, which has a <see cref="ContractObjective.Spec" />; what it leaves to
    ///     chance comes from <paramref name="seed" /> (the contract's and objective's ids).
    /// </summary>
    public static ObjectiveCheck For(ContractObjective objective, string seed = "")
    {
        ObjectiveCheck check = objective.Spec switch
        {
            { Kind: ObjectiveKind.Survive } spec => new SurviveCheck(objective.Label, spec.Seconds),
            { Kind: ObjectiveKind.Reach } spec => new ReachCheck(objective.Label, spec),
            { Kind: ObjectiveKind.Destroy } spec => new DestroyCheck(objective.Label, spec.Need),
            { Kind: ObjectiveKind.Recover } spec => new RecoverCheck(objective.Label, spec.DeliverLabel ?? objective.Label, spec.Radius),
            { Kind: ObjectiveKind.Protect, Protect: { } terms } => new ProtectCheck(objective.Label, terms),
            { Kind: ObjectiveKind.Spare or ObjectiveKind.Allies } spec => new SpareCheck(objective.Label, spec.Losses),
            { Kind: ObjectiveKind.Escort, Escort: { } terms } => new EscortCheck(objective.Label, terms),
            { Kind: ObjectiveKind.Rest, Rest: { } terms } => new RestCheck(objective.Label, terms),
            { Kind: ObjectiveKind.Work } spec => new WorkCheck(objective.Label, spec.Sites, spec.Seconds,
                spec.Find ? SeededRandom.From($"{seed}/find").Range(0, spec.Sites - 1) : null),
            _ => throw new ArgumentException($"Objective '{objective.Id}' isn't one the game mode adds", nameof(objective))
        };
        check.Within = objective.Spec.Within;
        return check;
    }

    /// <summary>Advances the check with what the mission shows now; nothing changes once it is decided.</summary>
    public void Update(ObjectiveInput input)
    {
        if (State != ObjectiveCheckState.Active)
            return;
        _elapsed += input.DeltaSeconds;
        State = Advance(input);
        if (State == ObjectiveCheckState.Active && _elapsed >= Within)
            State = ObjectiveCheckState.Failed;
    }

    private static string Clock(double seconds) => $" {Formats.Clock((int)Math.Ceiling(Math.Max(0, seconds)))}";

    /// <summary>Advances the check; returns where it stands after <paramref name="input" />.</summary>
    private protected abstract ObjectiveCheckState Advance(ObjectiveInput input);

    // Holds out for a number of seconds of mission time while active; the HUD shows the time left and seconds held.
    private sealed class SurviveCheck : ObjectiveCheck
    {
        private double _held;

        public SurviveCheck(string label, int seconds) : base(label) => Quota = seconds;

        private protected override double? SecondsLeft => Quota - _held;

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            _held = Math.Min(Quota, _held + input.DeltaSeconds);
            Progress = (int)_held;
            return _held >= Quota ? ObjectiveCheckState.Completed : ObjectiveCheckState.Active;
        }
    }

    // Completes once the player's unit is within the radius of the place, or with seconds, once it was there for as long in
    // all. The time stands still while the unit is elsewhere and, when the place has to be clear, while enemies are there;
    // the HUD shows the time left and the seconds stayed.
    private sealed class ReachCheck : ObjectiveCheck
    {
        private readonly ObjectiveSpec _spec;
        private double _stayed;
        private bool _contested;

        public ReachCheck(string label, ObjectiveSpec spec) : base(label)
        {
            _spec = spec;
            Quota = Math.Max(1, spec.Seconds);
        }

        private protected override double? SecondsLeft => _spec.Seconds > 0 ? Quota - _stayed : null;

        private protected override string Note => _contested ? ", contested" : "";

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            var there = input.PlayerDistance <= _spec.Radius;
            _contested = there && _spec is { Seconds: > 0, Clear: true } && input.Contested;
            if (!there || _contested)
                return ObjectiveCheckState.Active;
            _stayed = _spec.Seconds > 0 ? Math.Min(Quota, _stayed + input.DeltaSeconds) : Quota;
            Progress = (int)_stayed;
            return _stayed >= Quota ? ObjectiveCheckState.Completed : ObjectiveCheckState.Active;
        }
    }

    // Counts the units destroyed of those fielded; completes once every fielded unit is destroyed, and fails once one
    // escapes or once they can't be fielded any more, keeping the count it had. With a need, it counts up to it, completes
    // there, and fails once too many escaped or failed to spawn and no more can come.
    private sealed class DestroyCheck(string label, int? need) : ObjectiveCheck(label)
    {
        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            if (input.Targets is not { } targets)
                return ObjectiveCheckState.Active;
            if (targets.Unfieldable)
                return ObjectiveCheckState.Failed;
            Quota = need ?? targets.Fielded;
            Progress = Math.Min(targets.Destroyed, Quota);
            if (need != null && targets.Destroyed >= need)
                return ObjectiveCheckState.Completed;
            if (need != null)
                return !targets.Coming && targets.Fielded - targets.Escaped - targets.Missed < need ? ObjectiveCheckState.Failed : ObjectiveCheckState.Active;
            if (targets.Escaped > 0)
                return ObjectiveCheckState.Failed;
            return targets.Fielded > 0 && targets.Destroyed >= targets.Fielded ? ObjectiveCheckState.Completed : ObjectiveCheckState.Active;
        }
    }

    // Fails once its losses are reached or the units can't be fielded any more; completes with the mission once units were
    // fielded. The HUD shows the units not destroyed.
    private sealed class SpareCheck(string label, int losses) : ObjectiveCheck(label)
    {
        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            if (input.Targets is not { } targets)
                return ObjectiveCheckState.Active;
            if (targets.Unfieldable)
                return ObjectiveCheckState.Failed;
            Progress = targets.Fielded - targets.Destroyed;
            Quota = targets.Fielded;
            if (targets.Destroyed >= losses)
                return ObjectiveCheckState.Failed;
            return input.MissionCompleted && targets.Fielded > 0 ? ObjectiveCheckState.Completed : ObjectiveCheckState.Active;
        }
    }

    // Counts the units home up to those it needs; completes there, and fails once too few are left to get there.
    private sealed class EscortCheck : ObjectiveCheck
    {
        private readonly EscortTerms _terms;

        public EscortCheck(string label, EscortTerms terms) : base(label)
        {
            _terms = terms;
            Quota = terms.Needed;
        }

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            if (input.Escorted is not { } tally)
                return ObjectiveCheckState.Active;
            Progress = Math.Min(tally.Home, Quota);
            if (tally.Home >= Quota)
                return ObjectiveCheckState.Completed;
            return _terms.Count - tally.Lost < Quota ? ObjectiveCheckState.Failed : ObjectiveCheckState.Active;
        }
    }

    // Counts the pieces done beyond the share; completes with the last, and fails, keeping its count, once none is left to do.
    private sealed class RestCheck : ObjectiveCheck
    {
        private readonly RestTerms _terms;

        public RestCheck(string label, RestTerms terms) : base(label)
        {
            _terms = terms;
            Quota = terms.Pieces;
        }

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            if (input.Pieces is not { } tally)
                return ObjectiveCheckState.Active;
            Progress = _terms.Done(tally);
            if (Progress >= Quota)
                return ObjectiveCheckState.Completed;
            return tally.Done + tally.Lost >= tally.Total ? ObjectiveCheckState.Failed : ObjectiveCheckState.Active;
        }
    }

    // Switches to the delivery label once the player's unit carries the cargo, and completes once it brings the cargo
    // within the radius of the delivery point.
    private sealed class RecoverCheck : ObjectiveCheck
    {
        private readonly string _deliverLabel;
        private readonly double _radius;
        private bool _carried;

        public RecoverCheck(string label, string deliverLabel, double radius) : base(label)
        {
            _deliverLabel = deliverLabel;
            _radius = radius;
            Quota = 1;
        }

        private protected override string Name => _carried ? _deliverLabel : BaseLabel;

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            _carried |= input.Carried;
            if (!_carried || input.PlayerDistance is not { } distance || distance > _radius)
                return ObjectiveCheckState.Active;
            Progress = 1;
            return ObjectiveCheckState.Completed;
        }
    }

    // Fails once its losses are reached; completes after its seconds, once the area is safe or with the mission. The HUD
    // shows the time left, if it has seconds, and the sites standing. Until cleared, the area counts as cleared only after
    // the force has fielded units, and a force that fielded none and can't any more fails it, since nothing would ever
    // test the sites.
    private sealed class ProtectCheck : ObjectiveCheck
    {
        private readonly ProtectTerms _terms;
        private double _held;

        public ProtectCheck(string label, ProtectTerms terms) : base(label)
        {
            _terms = terms;
            Quota = terms.Sites;
            Progress = terms.Sites;
        }

        private protected override double? SecondsLeft => _terms.Seconds - _held;

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            Quota = input.SitesTotal;
            Progress = Math.Max(0, input.SitesTotal - input.SitesLost);
            if (input.SitesLost >= Math.Min(_terms.Losses ?? input.SitesTotal, input.SitesTotal))
                return ObjectiveCheckState.Failed;
            if (_terms.UntilCleared && input.Force is { Unfieldable: true })
                return ObjectiveCheckState.Failed;
            _held += input.DeltaSeconds;
            var held = _terms.Seconds is { } seconds && _held >= seconds;
            var cleared = _terms.UntilCleared && input.AreaSafe && input.Force is { Fielded: > 0 };
            return held || cleared || input.MissionCompleted ? ObjectiveCheckState.Completed : ObjectiveCheckState.Active;
        }
    }
}

/// <summary>
///     The rules of a work objective: interacting with a spot that isn't done starts its work, which takes the objective's
///     seconds, runs while the player's unit stays within <see cref="Radius" /> of the spot and is dropped when it leaves or
///     starts on another spot. It completes once every spot is done. The HUD shows the spots done, and while a spot is worked
///     the time left at it.
/// </summary>
public sealed class WorkCheck : ObjectiveCheck
{
    /// <summary>How far from a spot the player's unit works it.</summary>
    public const double Radius = 12;

    private readonly bool[] _done;
    private readonly int _seconds;
    private readonly int? _found;
    private double _worked;

    internal WorkCheck(string label, int sites, int seconds, int? found = null) : base(label)
    {
        _found = found;
        _done = new bool[sites];
        _seconds = seconds;
        Quota = sites;
    }

    /// <summary>The spot the player's unit works, or null.</summary>
    public int? Working { get; private set; }

    /// <summary>The time left at the spot the player's unit works, or null.</summary>
    public double? WorkLeft => Working == null ? null : Math.Max(0, _seconds - _worked);

    private protected override double? SecondsLeft => WorkLeft;

    /// <summary>True once <paramref name="spot" /> is done.</summary>
    public bool IsDone(int spot) => _done[spot];

    private protected override ObjectiveCheckState Advance(ObjectiveInput input)
    {
        if (input.WorkStarted is { } started && started != Working && !_done[started])
        {
            Working = started;
            _worked = 0;
        }

        if (Working is not { } spot)
            return ObjectiveCheckState.Active;
        if (!(input.SpotDistances[spot] <= Radius))
        {
            Working = null;
            return ObjectiveCheckState.Active;
        }

        _worked += input.DeltaSeconds;
        if (_worked < _seconds)
            return ObjectiveCheckState.Active;
        _done[spot] = true;
        Working = null;
        Progress = _done.Count(d => d);
        return spot == _found || Progress == Quota ? ObjectiveCheckState.Completed : ObjectiveCheckState.Active;
    }
}

/// <summary>Picking the place of an objective among the candidates its placement gives on the map.</summary>
public static class ObjectivePlaces
{
    /// <summary>
    ///     The index of a place among <paramref name="places" />, picked from a sequence seeded by <paramref name="seed" />
    ///     (the contract's and objective's ids) among those at least <see cref="SpawnSites.MinPlayerDistance" /> from
    ///     <paramref name="player" /> (the player's unit); the farthest when none is that far. Any place when
    ///     <paramref name="player" /> is unknown.
    /// </summary>
    public static int Pick(IReadOnlyList<Vector2> places, Vector2? player, string seed)
    {
        var random = SeededRandom.From(seed);
        var sites = places.Select((p, i) => new SpawnSite(i, p)).ToList();
        var from = player ?? new Vector2(float.MaxValue, float.MaxValue);
        return SpawnSites.Spread(sites, from, new Dictionary<int, int>(), n => random.Range(0, n - 1));
    }

    /// <summary>How far from its delivery point the cargo of a recover objective lies.</summary>
    public const float MinDeliveryDistance = 120f;

    /// <summary>
    ///     The index of the place of a recover objective's cargo among <paramref name="places" />, picked as
    ///     <see cref="Pick" /> does among the places at least <see cref="MinDeliveryDistance" /> from the farthest of the
    ///     <paramref name="deliveries" /> (the candidates of its delivery point); the farthest from them when none is.
    /// </summary>
    public static int PickCargo(IReadOnlyList<Vector2> places, IReadOnlyCollection<Vector2> deliveries, Vector2? player, string seed)
    {
        float ToDelivery(int place) => deliveries.Select(d => Vector2.Distance(places[place], d)).DefaultIfEmpty(float.MaxValue).Max();
        return PickAmong(places, i => ToDelivery(i) >= MinDeliveryDistance, player, seed) ?? Farthest(places, ToDelivery);
    }

    /// <summary>
    ///     The index of a recover objective's delivery point among <paramref name="places" />, picked as
    ///     <see cref="Pick" /> does away from the <paramref name="cargo" />'s place, among the places farther than the
    ///     delivery <paramref name="radius" /> from it, so picking up the cargo doesn't deliver it; the farthest when none is.
    /// </summary>
    public static int PickDelivery(IReadOnlyList<Vector2> places, Vector2 cargo, double radius, string seed)
    {
        float ToCargo(int place) => Vector2.Distance(places[place], cargo);
        return PickAmong(places, i => ToCargo(i) > radius, cargo, seed) ?? Farthest(places, ToCargo);
    }

    // The place Pick picks among those that fit; none when no place does.
    private static int? PickAmong(IReadOnlyList<Vector2> places, Func<int, bool> fits, Vector2? from, string seed)
    {
        var fitting = Enumerable.Range(0, places.Count).Where(fits).ToList();
        return fitting.Count == 0 ? null : fitting[Pick(fitting.Select(i => places[i]).ToList(), from, seed)];
    }

    private static int Farthest(IReadOnlyList<Vector2> places, Func<int, float> distance) =>
        Enumerable.Range(0, places.Count).OrderByDescending(distance).First();

    /// <summary>How far apart sites and spots are put around a place when the placement gives too few places.</summary>
    public const float SiteSpacing = 20f;

    // The rings around a place that are searched for room.
    private const int MaxRings = 5;

    /// <summary>
    ///     The positions of <paramref name="count" /> spots of a work objective, each where <paramref name="ground" /> puts
    ///     its place, clear of each other and of the spots other objectives already hold (<paramref name="taken" />): the
    ///     first as <see cref="Pick" /> picks it among the free places, the others any free places from a sequence seeded by
    ///     <paramref name="seed" />. When there are too few, the rest go on rings <see cref="SiteSpacing" /> apart around the
    ///     first (around the picked place when none is free).
    /// </summary>
    public static IReadOnlyList<Vector2> Spots(IReadOnlyList<Vector2> places, Vector2? player, string seed, int count,
        Func<Vector2, Vector2> ground, IReadOnlyCollection<Vector2>? taken = null)
    {
        var layout = new Layout(count, ground, taken);
        var free = places.Where(layout.HasRoomAt).ToList();
        var pool = free.Count > 0 ? free : places;
        var anchor = pool[Pick(pool, player, seed)];
        var random = SeededRandom.From($"{seed}/spots");
        for (Vector2? next = free.Count > 0 ? anchor : null; next is { } spot && !layout.IsFull;)
        {
            layout.Add(spot);
            free.RemoveAll(p => !layout.HasRoomAt(p));
            next = free.Count > 0 ? random.Pick(free) : null;
        }

        return layout.FillAround(anchor);
    }

    /// <summary>
    ///     The positions of <paramref name="count" /> sites of a protect objective, each where <paramref name="ground" /> puts
    ///     its place, clear of each other and of the sites other objectives already hold (<paramref name="taken" />): the
    ///     first free place as <see cref="Pick" /> picks it, or with <paramref name="nearPlayer" /> the free place nearest the
    ///     player's unit, then the free places nearest it. When there are too few, the rest go on rings
    ///     <see cref="SiteSpacing" /> apart around the first (around the picked place when none is free).
    /// </summary>
    public static IReadOnlyList<Vector2> Sites(IReadOnlyList<Vector2> places, Vector2? player, string seed, int count,
        Func<Vector2, Vector2> ground, IReadOnlyCollection<Vector2>? taken = null, bool nearPlayer = false)
    {
        var layout = new Layout(count, ground, taken);
        var free = places.Where(layout.HasRoomAt).Distinct().ToList();
        var pool = free.Count > 0 ? free : places;
        var anchor = nearPlayer && player is { } unit ? pool.OrderBy(p => Vector2.Distance(p, unit)).First() : pool[Pick(pool, player, seed)];
        foreach (var place in free.OrderBy(p => Vector2.Distance(p, anchor)))
            layout.AddIfRoom(place);
        return layout.FillAround(anchor);
    }

    /// <summary>
    ///     True when <paramref name="positions" /> are clear of each other and of <paramref name="taken" />, which
    ///     <see cref="Sites" /> and <see cref="Spots" /> give unless the ground has no room around the place.
    /// </summary>
    public static bool AreSpaced(IReadOnlyList<Vector2> positions, IReadOnlyCollection<Vector2>? taken = null) =>
        positions.Select((p, i) => Clearance(p, positions.Skip(i + 1).Concat(taken ?? []))).All(c => c >= SiteSpacing / 2);

    private static float Clearance(Vector2 position, IEnumerable<Vector2> others) =>
        others.Select(o => Vector2.Distance(position, o)).DefaultIfEmpty(float.MaxValue).Min();

    // The positions of an objective as they are picked, each on the ground of its place.
    private sealed class Layout(int count, Func<Vector2, Vector2> ground, IEnumerable<Vector2>? taken)
    {
        private readonly List<Vector2> _positions = [];
        private readonly List<Vector2> _taken = (taken ?? []).ToList();

        public bool IsFull => _positions.Count >= count;

        public bool HasRoomAt(Vector2 place) => ClearanceAt(place) >= SiteSpacing / 2;

        public void Add(Vector2 place) => _positions.Add(ground(place));

        public void AddIfRoom(Vector2 place)
        {
            if (!IsFull && HasRoomAt(place))
                Add(place);
        }

        // Fills up with the places on rings around the anchor, then, without room there, with those that stand farthest apart.
        public IReadOnlyList<Vector2> FillAround(Vector2 anchor)
        {
            foreach (var place in Rings(anchor))
                AddIfRoom(place);
            while (!IsFull)
                Add(Rings(anchor).OrderByDescending(ClearanceAt).First());
            return _positions;
        }

        private float ClearanceAt(Vector2 place) => Clearance(ground(place), _positions.Concat(_taken));

        private static IEnumerable<Vector2> Rings(Vector2 anchor) =>
            from ring in Enumerable.Range(1, MaxRings)
            from step in Enumerable.Range(0, 6 * ring)
            let angle = 2 * Math.PI * step / (6 * ring)
            select anchor + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * SiteSpacing * ring;
    }
}
