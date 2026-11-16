using System;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of an objective the game mode adds (<see cref="ContractObjectives" />), one subclass per kind: feeds
///     the objective's <see cref="ObjectiveCheck" /> with what its kind reads from the mission (<see cref="Input" />)
///     while its <c>MissionObjective</c> is active, and reports to the game's objective flow. It is an
///     <c>EliminationTarget</c> so that <c>MissionObjective.CountObjectiveProgress</c> shows the check's
///     <see cref="ObjectiveCheck.Progress" /> and <see cref="ObjectiveCheck.Quota" /> as the HUD counter, and it writes the
///     check's label into its objective type's <c>Name</c>, which <c>HudObjectiveItem</c> reads every frame (a survive
///     objective's countdown).
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(EliminationTarget), nameof(EliminationTarget.Progress))]
[RequiresMember(typeof(EliminationTarget), nameof(EliminationTarget.Quota))]
[RequiresMember(typeof(ObjectiveTarget), nameof(ObjectiveTarget.OnTargetComplete))]
[RequiresMember(typeof(ObjectiveTarget), nameof(ObjectiveTarget.OnTargetFailed))]
internal abstract class ContractTarget : EliminationTarget
{
    private ObjectiveCheck? _check;
    private ObjectiveTypeData? _type;
    private MissionObjective? _missionObjective;
    private bool _broken;

    /// <summary>The objective this target is for.</summary>
    protected ContractObjective Objective { get; private set; } = null!;

    /// <summary>The objective's seed text, the contract's and objective's ids.</summary>
    protected string Seed { get; private set; } = "";

    /// <summary>The objective's objects, shown while it is active.</summary>
    protected GameObject Objects { get; private set; } = null!;

    /// <summary>The target component for objectives of <paramref name="kind" />.</summary>
    public static Type For(ObjectiveKind kind) => kind switch
    {
        ObjectiveKind.Survive => typeof(SurviveTarget),
        ObjectiveKind.Reach => typeof(ReachTarget),
        ObjectiveKind.Destroy => typeof(DestroyTarget),
        ObjectiveKind.Recover => typeof(RecoverTarget),
        ObjectiveKind.Protect => typeof(ProtectTarget),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No target for this kind")
    };

    /// <summary>Prepares the target of <paramref name="objective" />, whose objective type is <paramref name="type" /> and objects <paramref name="objects" />.</summary>
    public virtual void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        Objective = objective;
        Seed = $"{contract.Id}/{objective.Id}";
        Objects = objects;
        _check = ObjectiveCheck.For(objective);
        _type = type;
        Quota = _check.Quota;
        Progress = _check.Progress;
    }

    // Replace EliminationTarget's, which count the game's elimination score, and ObjectiveTarget's, which would switch
    // the target object on and off with this object.
    private new void OnEnable()
    {
    }

    private new void OnDisable()
    {
    }

    /// <inheritdoc />
    public override void CheckTarget()
    {
        if (TargetFailed || _check == null || _broken || !Active())
            return;

        try
        {
            if (Input() is not { } input)
                return;
            _check.Update(input);
            Progress = _check.Progress;
            Quota = _check.Quota;
            _type!.Name = _check.Label;
            if (_check.State == ObjectiveCheckState.Completed)
                OnTargetComplete();
            else if (_check.State == ObjectiveCheckState.Failed)
                OnTargetFailed();
        }
        catch (Exception e)
        {
            _broken = true;
            MercHavocPlugin.Log.Error($"Objective '{Objective.Id}' could not be checked; it stays as it is", e);
        }
    }

    /// <summary>What the objective's check reads from the mission this frame, or null while it isn't ready to be checked.</summary>
    protected abstract ObjectiveInput? Input();

    private bool Active()
    {
        if (_missionObjective == null)
            _missionObjective = GetComponentInParent<MissionObjective>();
        return _missionObjective != null && _missionObjective.State == MissionObjective.ObjectiveState.active;
    }
}
