using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>Where an objective stands in the mission.</summary>
public enum ObjectiveProgress
{
    /// <summary>Its group hasn't started yet.</summary>
    Inactive,

    /// <summary>Being played.</summary>
    Active,

    /// <summary>Completed.</summary>
    Completed,

    /// <summary>Failed.</summary>
    Failed
}

/// <summary>One of the contract's objectives in the mission.</summary>
/// <param name="Id">The objective's id.</param>
/// <param name="Required">True for a required objective, false for a bonus one.</param>
/// <param name="Progress">Where it stands.</param>
public sealed record ObjectiveStatus(string Id, bool Required, ObjectiveProgress Progress)
{
    /// <summary>Whether the cargo of a recover objective was picked up; null for other objectives.</summary>
    public bool? PickedUp { get; init; }

    /// <summary>True once its cargo was picked up or, for one without cargo, it is completed.</summary>
    public bool Taken => PickedUp == true || Progress == ObjectiveProgress.Completed;

    /// <summary>True once it is completed or failed.</summary>
    public bool Resolved => Progress is ObjectiveProgress.Completed or ObjectiveProgress.Failed;
}

/// <summary>What a <see cref="ForceSchedule" /> sees of the mission at one moment.</summary>
public sealed record MissionSnapshot
{
    /// <summary>Mission time in seconds.</summary>
    public double Time { get; init; }

    /// <summary>The contract's objectives.</summary>
    public IReadOnlyList<ObjectiveStatus> Objectives { get; init; } = [];

    /// <summary>The contract's objective group being played, numbered from 1; 0 before the first starts, the group count + 1 after the last.</summary>
    public int Group { get; init; }

    /// <summary>True while the extraction is open.</summary>
    public bool ExtractionAvailable { get; init; }

    /// <summary>The player's unit's distance to the open extraction; null while it is closed or there is no unit.</summary>
    public double? ExtractionDistance { get; init; }

    /// <summary>The active enemy units on the map, the force's and any others.</summary>
    public int Enemies { get; init; }

    /// <summary>The units the force has fielded so far: its start, respawns and reinforcements.</summary>
    public int ForceFielded { get; init; }

    /// <summary>The force's units alive now, with those in drop pods still coming down.</summary>
    public int ForceLiving { get; init; }

    /// <summary>The contract's allies alive now.</summary>
    public int AlliesLiving { get; init; }

    /// <summary>The units of <see cref="ForceFielded" /> destroyed.</summary>
    public int ForceDestroyed { get; init; }

    /// <summary>True once a unit of the force was in combat.</summary>
    public bool Contact { get; init; }

    /// <summary>The player's unit's health in percent of full; null without the unit.</summary>
    public double? HealthPercent { get; init; }

    /// <summary>The squadmates lost so far.</summary>
    public int SquadmatesLost { get; init; }

    /// <summary>The squadmates still in the fight.</summary>
    public int SquadmatesAlive { get; init; }
}
