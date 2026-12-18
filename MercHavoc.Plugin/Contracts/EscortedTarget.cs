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
///     beside the player's unit, bound for the first place of its destination (<see cref="ScenePlaces" />), and marks each
///     unit on its way on the tac map, radar and HUD: the first mark is the target's <c>Target</c>, each other a
///     <see cref="MarkerTarget" />. An objective for another's units reads that objective's group and marks nothing. Its
///     check is fed the units home and lost.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class EscortedTarget : ContractTarget
{
    private readonly List<GameObject> _marks = [];
    private EscortTerms _terms = null!;
    private EscortGroup? _group;

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        _terms = objective.Spec!.Escort!;
        Target = objects;
        if (_terms.Of != null)
            return;
        for (var i = 0; i < _terms.Count; i++)
        {
            var mark = new GameObject($"Escorted {i + 1}");
            mark.transform.SetParent(objects.transform, false);
            mark.SetActive(false);
            _marks.Add(mark);
        }

        Target = _marks[0];
        Markers = _marks.Skip(1).Select(mark => MarkerTarget.For(mark, transform.parent)).ToList();
    }

    /// <inheritdoc />
    protected override ObjectiveInput? Input()
    {
        if (_group == null && (_terms.Of is { } of ? EscortGroup.Of(of) : Field()) is { } group)
            _group = group;
        if (_group == null)
        {
            Objects.SetActive(false);
            return null;
        }

        if (_terms.Of != null)
            Objects.SetActive(false);
        else
            Mark(_group);
        return new ObjectiveInput(Time.deltaTime, null) { Escorted = _group.Tally };
    }

    private EscortGroup? Field()
    {
        var player = PlayerUnit.Position();
        if (player == null && Time.timeSinceLevelLoad < PlacedTarget.PlayerWait)
            return null;
        var (places, _) = ScenePlaces.Candidates(Objective.Id, _terms.Destination);
        return EscortGroup.Field(Objective, player ?? (Vector2)transform.position, places.Count == 0 ? null : (Vector2)places[0]);
    }

    // Each mark follows its unit while it is on its way.
    private void Mark(EscortGroup group)
    {
        Objects.SetActive(true);
        for (var i = 0; i < _marks.Count; i++)
        {
            var unit = i < group.Units.Count ? group.Units[i] : null;
            var shown = unit is { Home: false, Lost: false };
            if (shown)
                _marks[i].transform.position = unit!.Position;
            if (_marks[i].activeSelf != shown)
                _marks[i].SetActive(shown);
        }
    }
}
