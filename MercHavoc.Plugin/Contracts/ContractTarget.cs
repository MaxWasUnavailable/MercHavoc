using System;
using System.Collections.Generic;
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
///     check's label into its objective type's <c>Name</c>, which <c>HudObjectiveItem</c> reads every frame (a
///     countdown). Once it is decided, completed or failed, the objective's objects are hidden, and their markers with them.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(EliminationTarget), nameof(EliminationTarget.Progress))]
[RequiresMember(typeof(EliminationTarget), nameof(EliminationTarget.Quota))]
[RequiresMember(typeof(ObjectiveTarget), nameof(ObjectiveTarget.OnTargetComplete))]
[RequiresMember(typeof(ObjectiveTarget), nameof(ObjectiveTarget.OnTargetFailed))]
internal abstract class ContractTarget : EliminationTarget
{
    private ObjectiveTypeData? _type;
    private MissionObjective? _missionObjective;
    private bool _broken;

    /// <summary>The objective this target is for.</summary>
    protected ContractObjective Objective { get; private set; } = null!;

    /// <summary>The id of the objective this target is for.</summary>
    public string ObjectiveId => Objective.Id;

    /// <summary>The objective's check.</summary>
    protected ObjectiveCheck Check { get; private set; } = null!;

    /// <summary>The targets that mark more of the objective's spots on the map, beside this one.</summary>
    public IReadOnlyList<ObjectiveTarget> Markers { get; protected set; } = [];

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
        ObjectiveKind.Work => typeof(WorkTarget),
        ObjectiveKind.Spare => typeof(SpareTarget),
        ObjectiveKind.Escort => typeof(EscortedTarget),
        ObjectiveKind.Rest => typeof(RestTarget),
        ObjectiveKind.Allies => typeof(AlliesTarget),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No target for this kind")
    };

    /// <summary>Prepares the target of <paramref name="objective" />, whose objective type is <paramref name="type" /> and objects <paramref name="objects" />.</summary>
    public virtual void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        Objective = objective;
        Seed = $"{contract.Id}/{objective.Id}";
        Objects = objects;
        Check = ObjectiveCheck.For(objective, Seed);
        _type = type;
        Quota = Check.Quota;
        Progress = Check.Progress;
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
        // The mission scene outlives the contract's run by a few frames.
        if (TargetFailed || _type == null || _broken || ContractRun.Contract == null || !Active())
            return;

        try
        {
            if (Input() is not { } input)
                return;
            Check.Update(input);
            Progress = Check.Progress;
            Quota = Check.Quota;
            _type.Name = Check.Label;
            if (Check.State == ObjectiveCheckState.Active)
                return;
            Objects.SetActive(false);
            if (Check.State == ObjectiveCheckState.Completed)
                OnTargetComplete();
            else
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

    /// <summary>True once the mission is completed.</summary>
    protected static bool MissionCompleted()
    {
        var handler = ContractRun.Handler();
        return handler != null && handler._completed;
    }

    /// <summary>True while the objective is played.</summary>
    protected bool Active()
    {
        if (_missionObjective == null)
            _missionObjective = GetComponentInParent<MissionObjective>();
        return _missionObjective != null && _missionObjective.State == MissionObjective.ObjectiveState.active;
    }
}
