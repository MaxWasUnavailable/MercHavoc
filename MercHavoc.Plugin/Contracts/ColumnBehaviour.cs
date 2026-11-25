using System.Collections.Generic;
using System.Linq;
using AI.Units;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The behaviour of a contract force's convoy or escort unit (<see cref="ForceOrder.Convoy" />,
///     <see cref="ForceOrder.Escort" />): it takes the place of every behaviour of the unit's <see cref="UnitStateMachine" />,
///     so the unit drives to <see cref="Destination" /> (<see cref="UnitBrain.SetMovePosition" />) at its speed factor
///     (<see cref="UnitBrain.SetMoveSpeedModifier" />) whatever its state, and holds where it is without one. Its weapons
///     still fire on what it sees, as the brain puts the state machine in combat on detection
///     (<see cref="UnitBrain.CheckActiveCombat" />). <see cref="Release" /> gives the unit its own behaviours back.
/// </summary>
[Feature(ForceDirector.FeatureName)]
[RequiresMember(typeof(UnitStateMachine), nameof(UnitStateMachine._unitBehaviours))]
[RequiresMember(typeof(UnitStateMachine.UnitBehaviourState), nameof(UnitStateMachine.UnitBehaviourState.Behaviour))]
[RequiresMember(typeof(UnitStateMachine), nameof(UnitStateMachine._currentBehaviour))]
[RequiresMember(typeof(UnitStateMachine), nameof(UnitStateMachine._currentState))]
[RequiresMember(typeof(UnitStateMachine), nameof(UnitStateMachine._defaultState))]
[RequiresMember(typeof(UnitBrain), nameof(UnitBrain.SetMovePosition))]
[RequiresMember(typeof(UnitBrain), nameof(UnitBrain.SetMoveSpeedModifier))]
[RequiresMember(typeof(UnitBrain), nameof(UnitBrain._followerEntity))]
internal sealed class ColumnBehaviour : UnitBehaviour
{
    private readonly List<UnitBehaviour> _own = [];
    private UnitStateMachine _machine = null!;
    private float _speed = 1f;

    /// <summary>The factor on the unit's speed.</summary>
    public float Speed
    {
        get => _speed;
        set
        {
            _speed = value;
            if (!Released)
                UnitBrain.SetMoveSpeedModifier(_speed);
        }
    }

    /// <summary>The speed the unit drives at with a free way, in units per second; 0 without a pathfinder.</summary>
    public float DrivingSpeed => (Object)UnitBrain._followerEntity == null ? 0f : UnitBrain._followerEntity.maxSpeed;

    /// <summary>Where the unit drives to, or null to hold where it is.</summary>
    public Vector2? Destination { get; set; }

    /// <summary>Where the unit is: its brain's object, which moves.</summary>
    public Vector2 Position => UnitBrain.transform.position;

    /// <summary>True once the unit has its own behaviours back.</summary>
    public bool Released { get; private set; }

    /// <summary>
    ///     Puts the behaviour in place of the behaviours of <paramref name="unit" />'s state machine, driving at
    ///     <paramref name="speed" /> times its speed; null when the unit has no state machine with behaviours and a brain.
    /// </summary>
    public static ColumnBehaviour? Attach(GameObject unit, float speed)
    {
        var machine = unit.GetComponentInChildren<UnitStateMachine>();
        if (machine == null || machine._unitBehaviours == null || machine._unitBehaviours.Count == 0)
            return null;
        var brain = machine._unitBehaviours.Select(s => s.Behaviour).Where(b => b != null).Select(b => b.UnitBrain).FirstOrDefault(b => b != null);
        if (brain == null)
            brain = machine.GetComponentInParent<UnitBrain>();
        if (brain == null)
            return null;

        var column = machine.gameObject.AddComponent<ColumnBehaviour>();
        column.UnitBrain = brain;
        column._machine = machine;
        column._speed = speed;
        foreach (var state in machine._unitBehaviours)
        {
            column._own.Add(state.Behaviour);
            state.Behaviour = column;
        }

        if (machine._currentBehaviour != null)
            machine._currentBehaviour.Exit();
        machine._currentBehaviour = column;
        column.Enter();
        return column;
    }

    /// <summary>Gives the unit its own behaviours back, in their default state.</summary>
    public void Release()
    {
        if (Released || _machine == null)
            return;
        Released = true;
        for (var i = 0; i < _own.Count; i++)
            _machine._unitBehaviours[i].Behaviour = _own[i];
        _machine._currentState = UnitState.None;
        _machine.SetState(_machine._defaultState);
    }

    /// <inheritdoc />
    public override void Enter() => UnitBrain.SetMoveSpeedModifier(_speed);

    /// <inheritdoc />
    public override void Exit() => UnitBrain.SetMoveSpeedModifier(1f);

    /// <inheritdoc />
    public override void Active() => UnitBrain.SetMovePosition(Destination ?? Position);
}
