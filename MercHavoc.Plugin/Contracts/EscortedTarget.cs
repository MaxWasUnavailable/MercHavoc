using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of an escort objective. Once the objective is active and the player's unit is in the scene (or after
///     <see cref="PlacedTarget.PlayerWait" /> seconds), an objective with a variant fields its units (<see cref="EscortGroup" />)
///     beside the player's unit, or beside the first spot of the work objective they are stranded at once it is placed, bound for the first place of its destination (<see cref="ScenePlaces" />),
///     or as a column at the end of the map's escort path nearer the player's unit, bound for its other end; an objective
///     for another's units reads that objective's group. While it is the first undecided objective counting the units
///     (<see cref="EscortGroup.Marks" />), it marks each unit on its way on the tac map, radar and HUD: the first mark is the
///     target's <c>Target</c>, each other a <see cref="MarkerTarget" />. So a bonus objective for all of them marks those
///     still walking once the required one is completed. The group marks its destination. Its check is fed the units home
///     and lost.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class EscortedTarget : ContractTarget
{
    private GameObject[] _marks = [];
    private bool[] _softened = [];
    private ObjectiveTypeData _look = null!;
    private EscortTerms _terms = null!;
    private int _difficulty;
    private EscortGroup? _group;

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        _terms = objective.Spec!.Escort!;
        _difficulty = contract.Difficulty;
        _look = type;
        _marks = Enumerable.Range(1, _terms.Count).Select(i => Mark(objects, $"Escorted {i}")).ToArray();
        _softened = new bool[_marks.Length];
        Target = _marks[0];
        Markers = _marks.Skip(1).Select(mark => MarkerTarget.For(mark, transform.parent)).ToList();
    }

    /// <inheritdoc />
    protected override ObjectiveInput? Input()
    {
        if (_group == null && (_terms.Of is { } of ? EscortGroup.Of(of) : Field()) is { } group)
        {
            _group = group;
            group.CountedBy(this);
        }

        if (_group == null)
        {
            Objects.SetActive(false);
            return null;
        }

        Mark(_group);
        return new ObjectiveInput(Time.deltaTime, null) { Escorted = _group.Tally };
    }

    private EscortGroup? Field()
    {
        var player = PlayerUnit.Position();
        if (player == null && Time.timeSinceLevelLoad < PlacedTarget.PlayerWait)
            return null;
        var near = player ?? (Vector2)transform.position;
        WorkTarget? work = null;
        if (_terms.Stranded != null)
        {
            work = StrandedWork();
            if (work == null || !work.IsPlaced)
                return null;
            near = StrandedSpot(work);
        }

        if (_terms.Column)
            return EscortGroup.Field(Objective, _difficulty, _look, near, null);
        var (places, _) = ScenePlaces.Candidates(Objective.Id, _terms.Destination);
        return EscortGroup.Field(Objective, _difficulty, _look, near, places.Count == 0 ? null : (Vector2)places[0], work);
    }

    /// <summary>
    ///     Where the running mission's escort units are to be stranded that aren't fielded yet: the first spot of each placed
    ///     work objective they are stranded at.
    /// </summary>
    public static IEnumerable<Vector2> StrandedSpots() =>
        ContractRun.Objectives().SelectMany(o => o.Targets ?? []).OfType<EscortedTarget>()
            .Where(t => t != null && t._group == null && t._terms is { Stranded: not null })
            .Select(t => t.StrandedWork())
            .Where(w => w != null && w.IsPlaced)
            .Select(w => StrandedSpot(w!));

    // The work objective the units are stranded at; null when it isn't in the scene.
    private WorkTarget? StrandedWork() =>
        ContractRun.Objectives().SelectMany(o => o.Targets ?? []).OfType<WorkTarget>().FirstOrDefault(t => t != null && t.ObjectiveId == _terms.Stranded);

    private static Vector2 StrandedSpot(WorkTarget work) => work.Spots.DefaultIfEmpty((Vector2)work.transform.position).First();

    private static GameObject Mark(GameObject objects, string name)
    {
        var mark = new GameObject(name);
        mark.transform.SetParent(objects.transform, false);
        mark.SetActive(false);
        return mark;
    }

    // Each mark follows its unit while it is on its way; all hidden while another objective marks them.
    private void Mark(EscortGroup group)
    {
        var marking = group.Marks(this);
        if (Objects.activeSelf != marking)
            Objects.SetActive(marking);
        if (!marking)
            return;

        for (var i = 0; i < _marks.Length; i++)
        {
            var unit = i < group.Units.Count ? group.Units[i] : null;
            var shown = unit is { Home: false, Lost: false };
            if (shown)
                _marks[i].transform.position = unit!.Position;
            if (shown && !_softened[i])
                _softened[i] = EscortBrackets.Soften(_marks[i]);
            if (_marks[i].activeSelf != shown)
                _marks[i].SetActive(shown);
        }
    }
}
