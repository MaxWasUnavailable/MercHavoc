using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Text;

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
public sealed record FactionEmployment(double PayMultiplier, int StandingGain);

/// <summary>The terms of a faction that keeps standing as the opposing force of contracts.</summary>
/// <param name="StandingLoss">Standing lost with it for a contract completed against it.</param>
/// <param name="FailedStandingLoss">Standing lost with it for a contract against it that failed.</param>
/// <param name="RecoveryDays">The days in which standing below 0 rises by 1, or null if it doesn't by itself.</param>
public sealed record FactionOpposition(int StandingLoss, int FailedStandingLoss, int? RecoveryDays);

/// <summary>
///     A unit a faction fields in generated forces: one of the game's unit groups, a variant, which spawns as an
///     enemy-side player vehicle, or a unit imported from another map.
/// </summary>
/// <param name="Id">Content id, unique within the faction.</param>
/// <param name="Group">What it spawns (<see cref="ForceUnit" />): the game's unit group asset name, <c>variant:&lt;id&gt;</c> or <c>import:&lt;id&gt;</c>.</param>
/// <param name="Units">How many units the group spawns; 1 for a variant or an import.</param>
/// <param name="Tier">1 light or support, 2 medium, 3 heavy, 4 elite or boss.</param>
/// <param name="Roles">What it does in a squad (<see cref="UnitRoles" />).</param>
/// <param name="Threat">
///     Its threat cost against a force's budget; 0 for a variant unit whose threat comes from its variant's market price
///     when the faction is fielded (<see cref="Faction.Fielding" />).
/// </param>
/// <param name="MinDifficulty">The lowest contract difficulty it is fielded at.</param>
/// <param name="MaxPerForce">How many of it the start, or one firing of a reinforcement, fields at most; null for no limit.</param>
/// <param name="Requires">The modded items it needs (<see cref="ModRequirement" />); it is left out while one isn't installed; null for none.</param>
/// <param name="FightingDistance">The distance a variant unit fights at (<see cref="Factions.FightingDistance" />); null for its faction's.</param>
public sealed record CatalogueUnit(
    string Id,
    string Group,
    int Units,
    int Tier,
    IReadOnlyList<string> Roles,
    int Threat,
    int MinDifficulty = 1,
    int? MaxPerForce = null,
    IReadOnlyList<string>? Requires = null,
    double? FightingDistance = null)
{
    /// <summary>The tier of its heaviest unit: its own, or a lower one where a group is rated above its units.</summary>
    public int UnitTier { get; init; } = Tier;

    /// <summary>The modded items it needs.</summary>
    public IReadOnlyList<string> Requires { get; init; } = Requires ?? [];

    /// <summary>The highest tier.</summary>
    public const int MaxTier = 4;

    /// <summary>The id of the variant it spawns, or null if it spawns none.</summary>
    public string? Variant => ForceUnit.Variant(Group);

    /// <summary>The id of the <see cref="UnitImport" /> it spawns, or null if it spawns none.</summary>
    public string? Import => ForceUnit.Import(Group);
}

/// <summary>The market stock of an employer: drawn from its catalogue variants on the market, the item variants they carry and its own offers.</summary>
/// <param name="ExclusiveFromTier">The lowest tier of its catalogue variants that are sold only in its stock.</param>
/// <param name="Offers">Further market listing keys in its stock's pool.</param>
public sealed record FactionMarket(int ExclusiveFromTier, IReadOnlyList<string> Offers);

/// <summary>A named line-up of a faction's catalogue units that recipes ask for by tag (e.g. <c>duel-2</c>).</summary>
/// <param name="Id">Content id, unique within the faction.</param>
/// <param name="Tags">The tags recipes ask for it by.</param>
/// <param name="Units">Ids of its catalogue units, one entry per unit group.</param>
public sealed record CatalogueSquad(string Id, IReadOnlyList<string> Tags, IReadOnlyList<string> Units);

/// <summary>The roles of catalogue units and squad pattern slots.</summary>
public static class UnitRoles
{
    /// <summary>The role of a unit fielded as a boss.</summary>
    public const string Boss = "boss";

    /// <summary>Every role.</summary>
    public static readonly IReadOnlyList<string> All = ["scout", "line", "assault", "fire-support", "gun", "swarm", "transport", "technical", Boss];
}

/// <summary>
///     A party of the setting: it may hire the outfit (<see cref="Employment" />), be fought (its <see cref="Units" /> and
///     <see cref="Squads" /> make up generated forces), or both. Its relations decide whom it hires the outfit against.
/// </summary>
/// <param name="Id">Content id; standing is kept per faction id.</param>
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
    /// <summary>The factor on the damage of a faction's enemy-side vehicles when its file sets none.</summary>
    public const double DefaultVehicleDamage = 0.14;

    private const string Article = "the ";

    /// <summary>
    ///     True when its catalogue also draws the units derived for installed modded chassis, while they are in use
    ///     (<see cref="Fielding" />).
    /// </summary>
    public bool DrawsModdedUnits { get; init; }

    /// <summary>
    ///     The factor on the damage its variant units deal, by difficulty: the weapons of the player-catalogue vehicles it
    ///     fields on the enemy side, which hit as hard as the player's own.
    /// </summary>
    public ByDifficulty VehicleDamage { get; init; } = DefaultVehicleDamage;

    /// <summary>
    ///     The factor on the size of its generated forces, by difficulty: on the threat they spend, and on the caps on a
    ///     start's units in a difficulty band, on its squads and on a reinforcement firing's units. A force of an exact size,
    ///     as duels have, keeps it.
    /// </summary>
    public ByDifficulty ForceSize { get; init; } = 1;

    /// <summary>
    ///     The factors on the damage of the weapons its unit groups carry, by the start of the weapon's object name
    ///     (<see cref="WeaponDamageOf" />).
    /// </summary>
    public IReadOnlyDictionary<string, double> WeaponDamage { get; init; } = new Dictionary<string, double>();

    /// <summary>The factor on the health and armor of its unit groups (<see cref="UnitHealthOf" />).</summary>
    public double UnitHealth { get; init; } = 1;

    /// <summary>The distance its variant units fight at, as far as their weapons allow (<see cref="Factions.FightingDistance" />).</summary>
    public double FightingDistance { get; init; } = Factions.FightingDistance.Default;

    /// <summary>The factors on the weights of force recipes against it, by recipe id; 1 for a recipe not listed.</summary>
    public IReadOnlyDictionary<string, double> RecipeFactors { get; init; } = new Dictionary<string, double>();

    /// <summary>True when its name reads as a plural, such as "Dune Raiders": briefing lines agree with it in number.</summary>
    public bool Plural { get; init; }

    /// <summary>How people say its name, such as "the Militia", for briefings and comms lines; null when they say <see cref="Name" />.</summary>
    public string? Short { get; init; }

    /// <summary>
    ///     Its name as a label: <see cref="Short" /> without its article, such as "Militia", or <see cref="Name" /> when
    ///     <see cref="Short" /> is null or has none, as a name factions share ("HIVE") doesn't.
    /// </summary>
    public string Label => Short?.StartsWith(Article, StringComparison.Ordinal) == true ? Formats.Capitalised(Short.Substring(Article.Length)) : Name;

    /// <summary>
    ///     The side it holds sectors of the strategic map as (<see cref="Worlds.Holder" />), which factions can share; null if it
    ///     holds none.
    /// </summary>
    public string? Holds { get; init; }

    /// <summary>The colour of its sectors on the strategic map, as <c>#RRGGBB</c>; null for none, only without <see cref="Holds" />.</summary>
    public string? Colour { get; init; }

    /// <summary>Its colour in the stripes of contested sectors and behind its emblem, as <c>#RRGGBB</c>; null for none, only without <see cref="Holds" />.</summary>
    public string? Stripe { get; init; }

    /// <summary>Its emblem; null for none, only without <see cref="Holds" />.</summary>
    public Emblem? Emblem { get; init; }

    /// <summary>Its market stock, sold to an outfit in its favour; null if it has none.</summary>
    public FactionMarket? Market { get; init; }

    /// <summary>Its terms as the opposing force of contracts; null if it keeps no standing as one.</summary>
    public FactionOpposition? Opposition { get; init; }

    /// <summary>True when it hires the outfit.</summary>
    public bool IsEmployer => Employment != null;

    /// <summary>
    ///     True when its catalogue lists variant units: its forces are player-catalogue vehicles under enemy AI, which no
    ///     map fields by itself.
    /// </summary>
    public bool FieldsVariants => Units.Any(unit => unit.Variant != null);

    /// <summary>True when it is hostile to the faction <paramref name="id" />.</summary>
    public bool IsHostileTo(string id) => Relations.TryGetValue(id, out var relation) && relation == FactionRelation.Hostile;

    /// <summary>
    ///     This faction fielding only what is installed: units that require a missing mod are left out, and so are the squads
    ///     that name them. <paramref name="notes" /> has one info line per entry left out.
    /// </summary>
    public Faction Available(ContentCatalog content, out IReadOnlyList<string> notes)
    {
        var lines = new List<string>();
        notes = lines;
        var units = Units.Where(unit => content.Missing(unit.Requires).Count == 0).ToList();
        lines.AddRange(Units.Except(units).Select(unit =>
            $"Faction '{Id}', unit '{unit.Id}' is left out: it requires {string.Join(", ", content.Missing(unit.Requires))}, which isn't installed"));
        return Keeping(units, lines);
    }

    /// <summary>
    ///     This faction fielding the variants that can be spawned now. A variant unit whose variant isn't
    ///     <paramref name="spawnable" /> (skipped for a missing mod, failing its check, or without a chassis the game can
    ///     spawn) is left out, and so are the squads that name it. A variant unit without a threat of its own takes the
    ///     threat of its variant's market <paramref name="price" /> (<see cref="PriceThreat" />), and is left out when the
    ///     market doesn't price it. A faction that <see cref="DrawsModdedUnits" /> adds the spawnable units of
    ///     <paramref name="modded" />, the catalogue units of the modded chassis in use, except those whose id its catalogue
    ///     already has. <paramref name="notes" /> has one info line per entry left out.
    /// </summary>
    public Faction Fielding(Func<string, bool> spawnable, Func<string, int?> price, IReadOnlyList<CatalogueUnit> modded,
        out IReadOnlyList<string> notes)
    {
        var lines = new List<string>();
        notes = lines;
        var units = new List<CatalogueUnit>();
        foreach (var unit in Units)
        {
            if (unit.Variant is not { } variant)
                units.Add(unit);
            else if (!spawnable(variant))
                lines.Add($"Faction '{Id}', unit '{unit.Id}' is left out: its variant '{variant}' can't be spawned");
            else if (unit.Threat > 0)
                units.Add(unit);
            else if (price(variant) is { } priced)
                units.Add(unit with { Threat = PriceThreat.Of(priced) });
            else
                lines.Add($"Faction '{Id}', unit '{unit.Id}' is left out: the market doesn't price its variant '{variant}', which its threat is computed from");
        }

        if (DrawsModdedUnits)
        {
            var drawn = modded.Where(unit => Units.All(own => own.Id != unit.Id) && unit.Variant is { } id && spawnable(id)).ToList();
            units.AddRange(drawn);
        }

        var squads = Squads.Where(squad => squad.Units.All(id => units.Any(unit => unit.Id == id))).ToList();
        lines.AddRange(Squads.Except(squads).Select(squad => $"Faction '{Id}', squad '{squad.Id}' is left out: it names a unit that is"));
        return units.SequenceEqual(Units) ? this : this with { Units = units, Squads = squads };
    }

    /// <summary>
    ///     This faction fielding only the imported units that are <paramref name="available" /> (by import id): the others are
    ///     left out, and so are the squads that name them. <paramref name="notes" /> has one info line per entry left out.
    /// </summary>
    public Faction Importing(Func<string, bool> available, out IReadOnlyList<string> notes)
    {
        var lines = new List<string>();
        notes = lines;
        var units = Units.Where(unit => unit.Import is not { } import || available(import)).ToList();
        lines.AddRange(Units.Except(units).Select(unit => $"Faction '{Id}', unit '{unit.Id}' is left out: its import '{unit.Import}' isn't available"));
        return Keeping(units, lines);
    }

    // This faction with units, and the squads that name only those; lines gets one line per squad left out.
    private Faction Keeping(IReadOnlyList<CatalogueUnit> units, List<string> lines)
    {
        var squads = Squads.Where(squad => squad.Units.All(id => units.Any(unit => unit.Id == id))).ToList();
        lines.AddRange(Squads.Except(squads).Select(squad => $"Faction '{Id}', squad '{squad.Id}' is left out: it names a unit that is"));
        return lines.Count == 0 ? this : this with { Units = units, Squads = squads };
    }

    /// <summary>The distance its units of the variant <paramref name="variant" /> fight at: their catalogue entry's, else the faction's.</summary>
    public double FightingDistanceOf(string variant) =>
        Units.FirstOrDefault(unit => string.Equals(unit.Variant, variant, StringComparison.OrdinalIgnoreCase))?.FightingDistance ?? FightingDistance;

    /// <summary>
    ///     The factor on the damage the weapon object <paramref name="weapon" /> deals on its unit group
    ///     <paramref name="group" />: that of the longest name in <see cref="WeaponDamage" /> it starts with. A weapon
    ///     without one, and every weapon of a boss, keeps the game's damage.
    /// </summary>
    public double WeaponDamageOf(string group, string weapon) =>
        IsBoss(group)
            ? 1
            : WeaponDamage.Where(factor => weapon.StartsWith(factor.Key, StringComparison.Ordinal))
                .OrderByDescending(factor => factor.Key.Length).Select(factor => factor.Value).DefaultIfEmpty(1).First();

    /// <summary>The factor on the health and armor of its unit group <paramref name="group" />; a boss keeps the game's.</summary>
    public double UnitHealthOf(string group) => IsBoss(group) ? 1 : UnitHealth;

    private bool IsBoss(string group) => Units.Any(unit => unit.Group == group && unit.Roles.Contains(UnitRoles.Boss));

    /// <summary>The factor on the weight of the recipe with <paramref name="id" /> when it is fought.</summary>
    public double RecipeFactor(string id) => RecipeFactors.TryGetValue(id, out var factor) ? factor : 1;

    /// <summary>The catalogue unit with <paramref name="id" />, or null.</summary>
    public CatalogueUnit? Unit(string id) => Units.FirstOrDefault(u => u.Id == id);
}
