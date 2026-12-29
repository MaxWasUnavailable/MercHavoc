using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a destroy objective: counts the units of the contract's force it destroys
///     (<see cref="ForceDirector.Tally" />), and fails when the force can't field them. Its marks follow living units it
///     counts (<see cref="ForceDirector.Counted" />), so the tac map, radar and HUD mark them: one mark, or as many as units
///     can be in the field (<see cref="Contract.MarksEach" />), the first the target's <c>Target</c> and the others with a
///     <see cref="MarkerTarget" /> each. A few times a second it picks the units to mark (<see cref="UnitMarks" />), none while
///     another active objective of its tag marks them: a required one, else the first. A mark without a unit is hidden.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class DestroyTarget : ContractTarget
{
    // Seconds between picks of the units to mark.
    private const float MarkInterval = 0.25f;

    // What stands between a unit of the squad and one it looks at: the map's colliders.
    private static readonly ContactFilter2D Terrain = new() { useTriggers = false, useLayerMask = true, layerMask = 1 };

    private static readonly RaycastHit2D[] Hit = new RaycastHit2D[1];

    private readonly List<GameObject> _marks = [];
    private IReadOnlyList<EnemyUnit> _marked = [];
    private UnitMarks _pick = null!;
    private float _nextMark;

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        var spec = objective.Spec!;
        _pick = new UnitMarks(spec.Reveal, contract.Difficulty);
        var marks = contract.Force != null && contract.MarksEach(spec.Tag) ? ForceDirector.MostCounted(contract.Force, spec.Tag) : 1;
        for (var i = 0; i < Math.Max(1, marks); i++)
        {
            var mark = new GameObject($"Mark {i + 1}");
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
        var tag = Objective.Spec!.Tag;
        if (ForceDirector.Tally(tag) is not { } targets)
            return null;
        if (targets.Unfieldable)
            MercHavocPlugin.Log.Error($"Objective '{Objective.Id}': the force can't field the units it counts; it fails");

        Mark(tag);
        return new ObjectiveInput(Time.deltaTime, null) { Targets = targets };
    }

    private void Mark(string? tag)
    {
        if (Time.time >= _nextMark)
        {
            _nextMark = Time.time + MarkInterval;
            var marked = Pick(ForceDirector.Counted(tag));
            if (Marking(tag) != this)
                marked = [];
            if (Objective.Spec!.Reveal != null)
                foreach (var unit in marked.Where(u => _marked.All(m => m.Id != u.Id)))
                    MercHavocPlugin.Log.Info($"Objective '{Objective.Id}': marks '{unit.Name}'");
            _marked = marked;
        }

        for (var i = 0; i < _marks.Count; i++)
        {
            var unit = i < _marked.Count && _marked[i].Alive ? _marked[i] : null;
            if (unit != null)
                _marks[i].transform.position = unit.Position;
            if (_marks[i].activeSelf != (unit != null))
                _marks[i].SetActive(unit != null);
        }
    }

    private IReadOnlyList<EnemyUnit> Pick(IReadOnlyList<EnemyUnit> living)
    {
        var squad = AiVehicles.OnSide(UnitSide.Player).Where(v => !v.IsDestroyed && !v.IsStoodDown && !AllyGroup.Has(v)).Select(v => v.Position).ToList();
        if (PlayerUnit.Position() is { } player)
            squad.Add(player);
        var marked = _pick.Update(living.Select(u => new MarkedUnit(u.Id, ScenePlaces.ToVector(u.Position))), squad.Select(p => ScenePlaces.ToVector(p)).ToList(), InSight);
        return living.Where(u => marked.Contains(u.Id)).ToList();
    }

    // The active objective that marks the units of the tag.
    private static DestroyTarget? Marking(string? tag) =>
        ContractRun.Objectives().SelectMany(o => o.Targets ?? []).OfType<DestroyTarget>()
            .Where(t => t != null && t.Objective.Spec!.Tag == tag && t.Active())
            .OrderByDescending(t => t.Objective.Required)
            .FirstOrDefault();

    private static bool InSight(Numerics.Vector2 from, Numerics.Vector2 to) =>
        Physics2D.Linecast(new Vector2(from.X, from.Y), new Vector2(to.X, to.Y), Terrain, Hit) == 0;
}
