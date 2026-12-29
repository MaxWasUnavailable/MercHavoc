using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Squads;

namespace MercHavoc.Core.Debriefs;

/// <summary>What happened to the outfit's units and the enemy in a contract's mission.</summary>
/// <param name="MainUnitId">The unit the player fielded, or null if unknown.</param>
/// <param name="MainUnitDestroyed">True if the main unit was destroyed, also after the mission's ending (such as on the way out).</param>
/// <param name="Squadmates">How the squadmates came out of it.</param>
/// <param name="Kills">Each enemy destroyed, once per enemy.</param>
/// <param name="SalvageSharePercent">The contract's salvage share.</param>
/// <param name="MainUnitHull">The main unit's hull health left as a fraction of full, or null if unknown.</param>
public sealed record MissionOutcome(
    int? MainUnitId,
    bool MainUnitDestroyed,
    IReadOnlyList<SquadmateOutcome> Squadmates,
    IReadOnlyList<Kill> Kills,
    int SalvageSharePercent,
    double? MainUnitHull = null)
{
    /// <summary>The outcome of a mission nothing is known about.</summary>
    public static MissionOutcome Unknown { get; } = new(null, false, [], [], 0);
}

/// <summary>What became of a unit in a debrief.</summary>
public enum UnitFateKind
{
    /// <summary>It came back.</summary>
    Returned,

    /// <summary>It was totaled and recovered as a wreck.</summary>
    Recovered,

    /// <summary>It was totaled and lost.</summary>
    Lost
}

/// <summary>A unit that deployed, and what became of it and its items.</summary>
/// <param name="UnitId">The unit's id.</param>
/// <param name="Name">The unit's name.</param>
/// <param name="Fate">What became of it.</param>
/// <param name="ItemsLost">The items that failed their survival roll, once per item.</param>
/// <param name="ItemsKept">The items that passed it; those of a lost unit went to stock.</param>
public sealed record UnitFate(int UnitId, string Name, UnitFateKind Fate, IReadOnlyList<string> ItemsLost, IReadOnlyList<string> ItemsKept);

/// <summary>
///     The debrief of a settled contract: its pay, what became of the units that deployed and their pilots, the enemies
///     destroyed, the contract's reward, and the salvage offered. The debrief stays open until the player claims their salvage picks.
/// </summary>
/// <param name="ContractId">The contract's id.</param>
/// <param name="ContractName">The contract's name.</param>
/// <param name="EmployerName">The employer's name.</param>
/// <param name="Ending">How the mission ended.</param>
/// <param name="Date">The day the mission ended.</param>
/// <param name="Pay">Scrip earned, bonuses included.</param>
/// <param name="StandingChange">The change in standing with the employer.</param>
/// <param name="Units">The units that deployed: the main unit first, then the squadmates.</param>
/// <param name="Kills">The names of the enemies destroyed, once per enemy.</param>
/// <param name="Rewards">Salvage the completed contract granted outright.</param>
/// <param name="SalvagePool">The salvage the destroyed enemies left, to pick from.</param>
/// <param name="Picks">How many pieces of the pool the outfit may claim.</param>
/// <param name="Claimed">The indexes in the pool the outfit claimed.</param>
/// <param name="Closed">True once the picks are claimed.</param>
/// <param name="Bonus">The part of <paramref name="Pay" /> earned by bonus objectives.</param>
/// <param name="NotorietyChange">The change in notoriety.</param>
/// <param name="Opposition">The change in standing with the target faction, or null for none.</param>
public sealed record Debrief(
    string ContractId,
    string ContractName,
    string EmployerName,
    ContractEnding Ending,
    CalendarDate Date,
    int Pay,
    int StandingChange,
    IReadOnlyList<UnitFate> Units,
    IReadOnlyList<string> Kills,
    IReadOnlyList<Salvage> Rewards,
    IReadOnlyList<Salvage> SalvagePool,
    int Picks,
    IReadOnlyList<int> Claimed,
    bool Closed,
    int Bonus = 0,
    int NotorietyChange = 0,
    OppositionChange? Opposition = null)
{
    /// <summary>The pilots who flew the squadmates, in squad order.</summary>
    public IReadOnlyList<PilotFate> Pilots { get; init; } = [];
}
