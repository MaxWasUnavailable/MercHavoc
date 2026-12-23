using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Text;
using UI.TacMap;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a work objective: spots the player's unit interacts with (<see cref="InteractionSpot" />), placed by
///     <see cref="ObjectivePlaces.Spots" /> on walkable ground, worked by the rules of <see cref="WorkCheck" />. The prompt of
///     the spot being worked shows the time left, and a spot that is done is switched off. The spots after the first have
///     their tac map, radar and HUD markers from a <see cref="MarkerTarget" /> each.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class WorkTarget : PlacedTarget
{
    private readonly List<InteractionSpot> _spots = [];
    private string _prompt = "";
    private int? _used;

    /// <inheritdoc />
    public override IEnumerable<Vector2> Spots => _spots.Where(s => s.Object.activeSelf).Select(s => s.Position);

    private WorkCheck Work => (WorkCheck)Check;

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        _prompt = objective.Spec!.Prompt ?? objective.Label;
        for (var i = 0; i < objective.Spec.Sites; i++)
        {
            var spot = i;
            _spots.Add(new InteractionSpot(objects.transform, $"Spot {i + 1}", _prompt, () => _used = spot));
        }

        Target = _spots[0].Object;
        Markers = _spots.Skip(1).Select(spot => MarkerTarget.For(spot.Object, transform.parent)).ToList();
    }

    /// <inheritdoc />
    protected override IReadOnlyList<Vector3> Pick(IReadOnlyList<Vector3> candidates, Vector2? player)
    {
        var taken = ContractRun.Objectives()
            .SelectMany(o => o.Targets ?? [])
            .OfType<WorkTarget>()
            .Where(t => t != null && t != this && t.IsPlaced)
            .SelectMany(t => t._spots.Select(s => ScenePlaces.ToVector(s.Position)))
            .Concat(SiteGuns.Spots().Select(ScenePlaces.ToVector))
            .ToList();
        var spots = ObjectivePlaces.Spots(candidates.Select(c => ScenePlaces.ToVector(c)).ToList(), player is { } from ? ScenePlaces.ToVector(from) : null,
            Seed, _spots.Count, p => ScenePlaces.ToVector(GroundSpots.OnGround(p)), taken);
        ScenePlaces.WarnOfCrowding(Objective.Id, spots, taken);
        return spots.Select(p => new Vector3(p.X, p.Y)).ToList();
    }

    /// <inheritdoc />
    protected override void Placed(IReadOnlyList<Vector3> places)
    {
        for (var i = 0; i < _spots.Count; i++)
            _spots[i].Object.transform.position = places[i];
        Physics2D.SyncTransforms();
        foreach (var spot in _spots)
            spot.WarnOfOthers(Objective.Id);
    }

    /// <inheritdoc />
    protected override ObjectiveInput Input(Vector2? player)
    {
        for (var i = 0; i < _spots.Count; i++)
        {
            _spots[i].Prompt = Work.Working == i && Work.WorkLeft is { } left ? $"{_prompt} {Formats.Clock((int)Math.Ceiling(left))}" : _prompt;
            if (Work.IsDone(i) && _spots[i].Object.activeSelf)
            {
                _spots[i].Object.SetActive(false);
                MercHavocPlugin.Log.Info($"Objective '{Objective.Id}': spot {i + 1} of {_spots.Count} done");
            }
        }

        var used = _used;
        _used = null;
        return new ObjectiveInput(Time.deltaTime, null)
        {
            SpotDistances = _spots.Select(s => player is { } position ? Vector2.Distance(position, s.Position) : (double?)null).ToList(),
            WorkStarted = used
        };
    }
}

/// <summary>
///     A target that only marks its <c>Target</c> on the tac map, radar and HUD while that is active. It is one of its
///     objective's <c>Targets</c> but not a selected one, so the objective's completion, failure and counter ignore it. Its
///     marks look like the objective's unless it has a look of its own.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class MarkerTarget : ObjectiveTarget
{
    /// <summary>The look of its marks where it isn't the objective's (<see cref="ObjectiveMarks.Follow" />).</summary>
    public MarkLook? Look { get; private set; }

    /// <summary>Its marker on the tac map; null before the objective is active or without a look of its own.</summary>
    public TacMapMarker? Map { get; set; }

    /// <summary>A marker of <paramref name="marked" /> below <paramref name="parent" />, looking like its objective's marks or as <paramref name="look" />.</summary>
    public static MarkerTarget For(GameObject marked, Transform parent, MarkLook? look = null)
    {
        var host = new GameObject($"Marker {marked.name}");
        host.transform.SetParent(parent, false);
        var marker = host.AddComponent<MarkerTarget>();
        marker.Target = marked;
        marker.Look = look;
        return marker;
    }

    /// <summary>Puts the line of its look into the tac map's list, which keeps one line per name.</summary>
    public void List()
    {
        if (Map != null && Look is { Line: not null } look)
            Map.Type = look.Required ? TacMapMarker.MarkerType.MainObjective : TacMapMarker.MarkerType.SideObjective;
    }

    // Replace ObjectiveTarget's, which would switch the marked object on and off with this one.
    private new void OnEnable()
    {
    }

    private new void OnDisable()
    {
    }

    /// <inheritdoc />
    public override void CheckTarget()
    {
    }
}
