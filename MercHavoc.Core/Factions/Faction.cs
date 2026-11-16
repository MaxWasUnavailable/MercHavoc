using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Factions;

/// <summary>How a faction stands toward another.</summary>
public enum FactionRelation
{
    /// <summary>Hostile: as an employer, it hires the outfit against the other.</summary>
    Hostile,

    /// <summary>Neither hostile nor allied; the relation toward a faction a file doesn't list.</summary>
    Neutral,

    /// <summary>Allied.</summary>
    Allied
}

/// <summary>The terms of a faction that hires the outfit.</summary>
/// <param name="PayMultiplier">Factor on the pay and bonuses of its contracts.</param>
/// <param name="StandingGain">Standing gained with it for a completed contract.</param>
/// <param name="StandingLoss">Standing lost with it for a failed contract.</param>
public sealed record FactionEmployment(double PayMultiplier, int StandingGain, int StandingLoss);

/// <summary>A unit a faction fields in generated forces: one of the game's unit groups.</summary>
/// <param name="Id">Content id, unique within the faction.</param>
/// <param name="Group">The game's unit group asset name.</param>
/// <param name="Units">How many units the group spawns.</param>
/// <param name="Tier">1 light or support, 2 medium, 3 heavy, 4 elite or boss.</param>
/// <param name="Roles">What it does in a squad (<see cref="UnitRoles" />).</param>
/// <param name="Threat">Its threat cost against a force's budget.</param>
/// <param name="MinDifficulty">The lowest contract difficulty it is fielded at.</param>
/// <param name="MaxPerForce">How many of it the start, or one firing of a reinforcement, fields at most; null for no limit.</param>
public sealed record CatalogueUnit(
    string Id,
    string Group,
    int Units,
    int Tier,
    IReadOnlyList<string> Roles,
    int Threat,
    int MinDifficulty = 1,
    int? MaxPerForce = null)
{
    /// <summary>The highest tier.</summary>
    public const int MaxTier = 4;
}

/// <summary>A named line-up of a faction's catalogue units that recipes ask for by tag (e.g. <c>duel-2</c>).</summary>
/// <param name="Id">Content id, unique within the faction.</param>
/// <param name="Tags">The tags recipes ask for it by.</param>
/// <param name="Units">Ids of its catalogue units, one entry per unit group.</param>
public sealed record CatalogueSquad(string Id, IReadOnlyList<string> Tags, IReadOnlyList<string> Units);

/// <summary>The roles of catalogue units and squad pattern slots.</summary>
public static class UnitRoles
{
    /// <summary>Every role.</summary>
    public static readonly IReadOnlyList<string> All = ["scout", "line", "assault", "fire-support", "swarm", "transport", "technical", "boss"];
}

/// <summary>
///     A party of the setting: it may hire the outfit (<see cref="Employment" />), be fought (its <see cref="Units" /> and
///     <see cref="Squads" /> make up generated forces), or both. Its relations decide whom it hires the outfit against.
/// </summary>
/// <param name="Id">Content id; standing is kept per employer id.</param>
/// <param name="Name">Name for the player.</param>
/// <param name="Kind">What sort of faction it is, for briefings; empty if not set.</param>
/// <param name="EnemyType">
///     The game's enemy type asset that fields its units on a map whose own units belong to another faction; null if it
///     can only be fought on its own maps.
/// </param>
/// <param name="Employment">Its terms when it hires the outfit; null if it doesn't.</param>
/// <param name="Relations">Its relations toward other factions by id; a faction not listed is neutral.</param>
/// <param name="Units">Its unit catalogue.</param>
/// <param name="Squads">Its named squads.</param>
public sealed record Faction(
    string Id,
    string Name,
    string Kind,
    string? EnemyType,
    FactionEmployment? Employment,
    IReadOnlyDictionary<string, FactionRelation> Relations,
    IReadOnlyList<CatalogueUnit> Units,
    IReadOnlyList<CatalogueSquad> Squads)
{
    /// <summary>True when it hires the outfit.</summary>
    public bool IsEmployer => Employment != null;

    /// <summary>True when it is hostile to the faction <paramref name="id" />.</summary>
    public bool IsHostileTo(string id) => Relations.TryGetValue(id, out var relation) && relation == FactionRelation.Hostile;

    /// <summary>The catalogue unit with <paramref name="id" />, or null.</summary>
    public CatalogueUnit? Unit(string id) => Units.FirstOrDefault(u => u.Id == id);
}
