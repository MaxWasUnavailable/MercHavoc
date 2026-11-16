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
///     unknown or the objective has none.
/// </param>
public readonly record struct ObjectiveInput(double DeltaSeconds, double? PlayerDistance);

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
///     counter (<see cref="Progress" /> of <see cref="Quota" />).
/// </summary>
public abstract class ObjectiveCheck
{
    private protected ObjectiveCheck(string label) => BaseLabel = label;

    /// <summary>Where it stands.</summary>
    public ObjectiveCheckState State { get; private set; }

    /// <summary>The objective's name on the mission HUD.</summary>
    public abstract string Label { get; }

    /// <summary>The counter's progress.</summary>
    public int Progress { get; private protected set; }

    /// <summary>The counter's total.</summary>
    public int Quota { get; private protected set; }

    private protected string BaseLabel { get; }

    /// <summary>The check for <paramref name="objective" />, which has a <see cref="ContractObjective.Spec" />.</summary>
    public static ObjectiveCheck For(ContractObjective objective) => objective.Spec switch
    {
        { Kind: ObjectiveKind.Survive } spec => new SurviveCheck(objective.Label, spec.Seconds),
        { Kind: ObjectiveKind.Reach } spec => new ReachCheck(objective.Label, spec.Radius),
        _ => throw new ArgumentException($"Objective '{objective.Id}' isn't one the game mode adds", nameof(objective))
    };

    /// <summary>Advances the check with what the mission shows now; nothing changes once it is decided.</summary>
    public void Update(ObjectiveInput input)
    {
        if (State == ObjectiveCheckState.Active)
            State = Advance(input);
    }

    /// <summary>Advances the check; returns where it stands after <paramref name="input" />.</summary>
    private protected abstract ObjectiveCheckState Advance(ObjectiveInput input);

    // Holds out for a number of seconds of mission time while active; the HUD shows the time left and seconds held.
    private sealed class SurviveCheck : ObjectiveCheck
    {
        private double _held;

        public SurviveCheck(string label, int seconds) : base(label) => Quota = seconds;

        public override string Label => $"{BaseLabel} {Formats.Clock((int)Math.Ceiling(Math.Max(0, Quota - _held)))}";

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            _held = Math.Min(Quota, _held + input.DeltaSeconds);
            Progress = (int)_held;
            return _held >= Quota ? ObjectiveCheckState.Completed : ObjectiveCheckState.Active;
        }
    }

    // Completes once the player's unit is within the radius of the place.
    private sealed class ReachCheck : ObjectiveCheck
    {
        private readonly double _radius;

        public ReachCheck(string label, double radius) : base(label)
        {
            _radius = radius;
            Quota = 1;
        }

        public override string Label => BaseLabel;

        private protected override ObjectiveCheckState Advance(ObjectiveInput input)
        {
            if (input.PlayerDistance is not { } distance || distance > _radius)
                return ObjectiveCheckState.Active;
            Progress = 1;
            return ObjectiveCheckState.Completed;
        }
    }
}

/// <summary>Picking the place of a reach objective among the candidates its placement gives on the map.</summary>
public static class ObjectivePlaces
{
    /// <summary>
    ///     The index of a place among <paramref name="places" />, picked from a sequence seeded by <paramref name="seed" />
    ///     (the contract's and objective's ids) among those at least <see cref="SpawnSites.MinPlayerDistance" /> from the
    ///     player's unit; the farthest when none is that far. Any place when the player's unit is unknown.
    /// </summary>
    public static int Pick(IReadOnlyList<Vector2> places, Vector2? player, string seed)
    {
        var random = SeededRandom.From(seed);
        var sites = places.Select((p, i) => new SpawnSite(i, p)).ToList();
        var from = player ?? new Vector2(float.MaxValue, float.MaxValue);
        return SpawnSites.Spread(sites, from, new Dictionary<int, int>(), n => random.Range(0, n - 1));
    }
}
