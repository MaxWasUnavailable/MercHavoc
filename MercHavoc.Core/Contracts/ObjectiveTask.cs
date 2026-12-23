using System;

namespace MercHavoc.Core.Contracts;

/// <summary>What the player does at the marks of an objective, which their shape and colour show.</summary>
public enum ObjectiveTask
{
    /// <summary>Keep it from being destroyed.</summary>
    Defend,

    /// <summary>Destroy it.</summary>
    Attack,

    /// <summary>Go there.</summary>
    Move,

    /// <summary>Pick it up or work on it.</summary>
    Use
}

/// <summary>Which task an objective is.</summary>
public static class ObjectiveTasks
{
    /// <summary>
    ///     The task of <paramref name="objective" />, or null when it has nothing to mark (a time to hold out, units to leave
    ///     alone). One of the mission's own is told by the name of its objective type, which <paramref name="typeName" /> gives
    ///     by objective id; one for the pieces beyond a share is the task of the objective it goes on with.
    /// </summary>
    public static ObjectiveTask? Of(ContractObjective objective, Func<string, string?> typeName) => objective.Spec switch
    {
        null => OfMission(typeName(objective.Id)),
        { Rest: { } rest } => OfMission(typeName(rest.Of)),
        { Kind: ObjectiveKind.Protect or ObjectiveKind.Escort } => ObjectiveTask.Defend,
        { Kind: ObjectiveKind.Destroy } => ObjectiveTask.Attack,
        { Kind: ObjectiveKind.Reach } => ObjectiveTask.Move,
        { Kind: ObjectiveKind.Recover or ObjectiveKind.Work } => ObjectiveTask.Use,
        _ => null
    };

    // The game's types are "Collect Materials", "Escort Tortoise", "Elimination" and "Destroy" followed by a target.
    private static ObjectiveTask OfMission(string? typeName) => typeName?.Split(' ')[0] switch
    {
        "Collect" => ObjectiveTask.Use,
        "Escort" => ObjectiveTask.Defend,
        _ => ObjectiveTask.Attack
    };
}
