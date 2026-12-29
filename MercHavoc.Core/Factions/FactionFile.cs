using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Factions;

/// <summary>
///     The parsed faction files, one faction per file: JSON with a <c>schemaVersion</c>, the faction's <c>id</c>,
///     <c>name</c>, <c>plural</c> (true when the name reads as a plural), <c>short</c> (how people say the name), <c>kind</c> and <c>enemyType</c>, <c>holds</c> (the side it holds sectors as), with the
///     <c>colour</c> and <c>stripe</c> of its sectors (<c>#RRGGBB</c>) and its <c>emblem</c> (<see cref="Factions.Emblem" />), its <c>employment</c> terms if it hires the outfit, its
///     <c>opposition</c> terms if it keeps standing as the opposing force, its
///     <c>relations</c> (<c>hostile</c>, <c>neutral</c> or <c>allied</c> per faction id), and its unit catalogue:
///     <c>units</c> (each a unit <c>group</c>, a <c>variant</c> or an <c>import</c>, with a tier, roles and a threat cost, which a variant
///     takes from its price when left out, and for a variant optionally a <c>fightingDistance</c> of its own), named
///     <c>squads</c> with tags, an employer's <c>market</c> stock (<c>exclusiveFromTier</c>, the lowest tier of its
///     catalogue variants sold only there, and <c>offers</c>, further market listing keys), <c>drawsModdedUnits</c>, <c>vehicleDamage</c>, the factor on the damage its variant units deal
///     (<see cref="Faction.DefaultVehicleDamage" /> when left out), <c>fightingDistance</c>, the distance they fight at
///     (<see cref="FightingDistance.Default" /> when left out), <c>forceSize</c>, the factor on the size of its generated
///     forces, <c>weaponDamage</c>, factors on the damage of its unit groups' weapons by the start of their object names,
///     <c>unitHealth</c>, the factor on the health and armor of its unit groups, and <c>recipes</c>, a factor from 0 to <see cref="MaxRecipeFactor" />
///     per force recipe id on its weight against the faction. <c>vehicleDamage</c> and <c>forceSize</c> can differ by difficulty (<see cref="ByDifficulty" />). Comments are allowed and unknown fields are errors. Faction ids are unique across the files and relations name known factions;
///     variant ids are checked against the variants given, recipe ids when the recipes are parsed, import ids by the game mode,
///     unit group names by the game mode in a mission.
/// </summary>
public sealed class FactionFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The highest factor on a recipe's weight.</summary>
    public const double MaxRecipeFactor = 100;

    /// <summary>The lowest factor on the size of a faction's forces.</summary>
    public const double MinForceSize = 0.5;

    /// <summary>The highest factor on the size of a faction's forces.</summary>
    public const double MaxForceSize = 3;

    // The range of the factors on damage and health.
    private const double MinFactor = 0.01;
    private const double MaxFactor = 100;

    private static readonly Regex Colour = new("^#[0-9A-Fa-f]{6}$");

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private static readonly Dictionary<string, FactionRelation> RelationNames =
        Enum.GetValues(typeof(FactionRelation)).Cast<FactionRelation>().ToDictionary(r => r.ToString().ToLowerInvariant(), r => r);

    private FactionFile(IReadOnlyList<Faction>? factions, IReadOnlyList<string> errors)
    {
        Factions = factions;
        Errors = errors;
    }

    /// <summary>The factions in file order, or null if any file has problems.</summary>
    public IReadOnlyList<Faction>? Factions { get; }

    /// <summary>Problems found in the files, each naming its file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses the faction files <paramref name="files" />, as (name, JSON) pairs in the order given; a variant unit must
    ///     name one of <paramref name="variants" /> (ids match case-insensitively), or any variant without them. Problems
    ///     are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static FactionFile Parse(IEnumerable<(string Source, string Json)> files, IReadOnlyCollection<string>? variants = null)
    {
        var errors = new List<string>();
        var known = variants == null ? null : new HashSet<string>(variants, StringComparer.OrdinalIgnoreCase);
        var factions = files.Select(file => ParseOne(file.Json, file.Source, known, errors)).Where(f => f != null).Select(f => f!).ToList();

        var ids = factions.Select(f => f.Id).ToHashSet();
        foreach (var duplicate in factions.GroupBy(f => f.Id).Where(g => g.Count() > 1))
            errors.Add($"faction id '{duplicate.Key}' is used by {duplicate.Count()} files");
        foreach (var faction in factions)
            errors.AddRange(faction.Relations.Keys.Where(id => !ids.Contains(id)).Select(id => $"faction '{faction.Id}': relation toward unknown faction '{id}'"));
        if (factions.Count == 0 && errors.Count == 0)
            errors.Add("there are no factions");

        return errors.Count > 0 ? new FactionFile(null, errors) : new FactionFile(factions, []);
    }

    private static Faction? ParseOne(string json, string source, HashSet<string>? variants, List<string> errors)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            errors.Add($"{source}: invalid faction file: {e.Message}");
            return null;
        }

        if (file == null)
        {
            errors.Add($"{source}: invalid faction file: it is empty");
            return null;
        }

        if (file.SchemaVersion != CurrentSchemaVersion)
        {
            errors.Add($"{source}: unsupported faction file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
            return null;
        }

        var problems = new List<string>();
        if (!ContentId.IsValid(file.Id))
            problems.Add(ContentId.Rule);
        if (string.IsNullOrWhiteSpace(file.Name))
            problems.Add("the name is missing");
        if (file.Short != null && string.IsNullOrWhiteSpace(file.Short))
            problems.Add("the short name is blank");
        if (file.Holds != null && !ContentId.IsValid(file.Holds))
            problems.Add($"holds: {ContentId.Rule}");
        if (file.Holds != null && (file.Colour == null || file.Stripe == null || file.Emblem == null))
            problems.Add("holds: a faction that holds sectors needs a colour, a stripe and an emblem");
        problems.AddRange(new[] { ("colour", file.Colour), ("stripe", file.Stripe) }.Where(c => c.Item2 != null && !Colour.IsMatch(c.Item2))
            .Select(c => $"{c.Item1} must be #RRGGBB, not '{c.Item2}'"));
        if (file.Emblem != null && !Emblem.IsValid(file.Emblem))
            problems.Add($"emblem {Emblem.Rule}");
        if (file.VehicleDamage?.Problem("vehicleDamage", MinFactor, MaxFactor) is { } damageProblem)
            problems.Add(damageProblem);
        if (file.ForceSize?.Problem("forceSize", MinForceSize, MaxForceSize) is { } sizeProblem)
            problems.Add(sizeProblem);
        var weaponDamage = file.WeaponDamage ?? new Dictionary<string, double>();
        problems.AddRange(weaponDamage.Keys.Where(string.IsNullOrWhiteSpace).Select(_ => "weaponDamage: a weapon name is blank"));
        problems.AddRange(weaponDamage.Where(w => !IsFactor(w.Value)).Select(w => $"weaponDamage: the factor of '{w.Key}' must be {FactorRange}"));
        if (!IsFactor(file.UnitHealth))
            problems.Add($"unitHealth must be {FactorRange}");
        CheckDistance(file.FightingDistance, "", problems);

        FactionEmployment? employment = null;
        if (file.Employment is { } terms)
        {
            employment = new FactionEmployment(terms.PayMultiplier, terms.StandingGain);
            if (terms.PayMultiplier <= 0 || terms.StandingGain < 0)
                problems.Add("employment: payMultiplier must be positive and standingGain can't be negative");
        }

        FactionOpposition? opposition = null;
        if (file.Opposition is { } against)
        {
            opposition = new FactionOpposition(against.StandingLoss, against.FailedStandingLoss, against.RecoveryDays);
            if (against.StandingLoss < 0 || against.FailedStandingLoss < 0 || against.RecoveryDays is < 1)
                problems.Add("opposition: standing losses can't be negative and recoveryDays must be at least 1");
        }

        var relations = new Dictionary<string, FactionRelation>();
        foreach (var pair in file.Relations ?? new Dictionary<string, string>())
            if (pair.Key == file.Id)
                problems.Add("relations: it can't name itself");
            else if (RelationNames.TryGetValue(pair.Value ?? "", out var relation))
                relations[pair.Key] = relation;
            else
                problems.Add($"relations: '{pair.Value}' toward '{pair.Key}' isn't a relation; expected hostile, neutral or allied");

        FactionMarket? market = null;
        if (file.Market is { } stock)
        {
            market = new FactionMarket(stock.ExclusiveFromTier, stock.Offers ?? []);
            if (employment == null)
                problems.Add("market: only an employer has a market stock");
            if (stock.ExclusiveFromTier is < 1 or > CatalogueUnit.MaxTier)
                problems.Add($"market: exclusiveFromTier must be from 1 to {CatalogueUnit.MaxTier}");
            if (market.Offers.Any(string.IsNullOrWhiteSpace) || market.Offers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != market.Offers.Count)
                problems.Add("market: offers can't be blank or repeated");
        }

        var factors = file.Recipes ?? new Dictionary<string, double>();
        problems.AddRange(factors.Where(f => !(f.Value >= 0 && f.Value <= MaxRecipeFactor))
            .Select(f => FormattableString.Invariant($"recipes: the factor of '{f.Key}' must be from 0 to {MaxRecipeFactor}")));

        var units = (file.Units ?? []).Select(u => ToUnit(u, variants, problems)).ToList();
        CheckIds("unit", units.Select(u => u.Id), problems);
        problems.AddRange(units.Where(u => u.Variant != null).GroupBy(u => u.Variant, StringComparer.OrdinalIgnoreCase)
            .Where(same => same.Select(u => u.FightingDistance).Distinct().Count() > 1)
            .Select(same => $"units {string.Join(", ", same.Select(u => $"'{u.Id}'"))}: the same variant with different fightingDistance"));
        var squads = (file.Squads ?? []).Select(s => new CatalogueSquad(s.Id, s.Tags ?? [], s.Units ?? [])).ToList();
        CheckIds("squad", squads.Select(s => s.Id), problems);
        foreach (var squad in squads)
        {
            if (squad.Tags.Count == 0 || squad.Tags.Any(string.IsNullOrWhiteSpace))
                problems.Add($"squad '{squad.Id}': needs tags");
            if (squad.Units.Count == 0)
                problems.Add($"squad '{squad.Id}': needs units");
            problems.AddRange(squad.Units.Where(id => units.All(u => u.Id != id)).Distinct().Select(id => $"squad '{squad.Id}': unknown unit '{id}'"));
        }

        errors.AddRange(problems.Select(p => $"{source}: faction '{file.Id}': {p}"));
        return new Faction(file.Id, file.Name, file.Kind, file.EnemyType, employment, relations, units, squads)
        {
            DrawsModdedUnits = file.DrawsModdedUnits,
            VehicleDamage = file.VehicleDamage ?? Faction.DefaultVehicleDamage,
            ForceSize = file.ForceSize ?? 1,
            WeaponDamage = weaponDamage,
            UnitHealth = file.UnitHealth,
            FightingDistance = file.FightingDistance ?? FightingDistance.Default,
            RecipeFactors = factors,
            Plural = file.Plural,
            Short = file.Short,
            Holds = file.Holds,
            Colour = file.Colour,
            Stripe = file.Stripe,
            Emblem = file.Emblem == null ? null : new Emblem(file.Emblem),
            Opposition = opposition,
            Market = market
        };
    }

    private static CatalogueUnit ToUnit(UnitDto dto, HashSet<string>? variants, List<string> problems)
    {
        var where = $"unit '{dto.Id}'";
        var hasGroup = !string.IsNullOrWhiteSpace(dto.Group);
        var hasVariant = !string.IsNullOrWhiteSpace(dto.Variant);
        var hasImport = !string.IsNullOrWhiteSpace(dto.Import);
        if (new[] { hasGroup, hasVariant, hasImport }.Count(has => has) != 1)
            problems.Add($"{where}: needs a unit group, a variant or an import, just one of them");
        if (dto.Units < 1)
            problems.Add($"{where}: units must be at least 1");
        if (hasVariant && dto.Units != 1)
            problems.Add($"{where}: a variant unit is one vehicle; leave units out");
        if (hasImport && dto.Units != 1)
            problems.Add($"{where}: an imported unit is one unit; leave units out");
        if (hasVariant && variants != null && !variants.Contains(dto.Variant!))
            problems.Add($"{where}: unknown variant '{dto.Variant}'");
        if (dto.Tier is < 1 or > CatalogueUnit.MaxTier)
            problems.Add($"{where}: tier must be from 1 to {CatalogueUnit.MaxTier}");
        if (dto.UnitTier != null && (dto.Units < 2 || dto.UnitTier < 1 || dto.UnitTier >= dto.Tier))
            problems.Add($"{where}: unitTier is for a group of several units and must be from 1 to below its tier");
        var roles = dto.Roles ?? [];
        if (roles.Count == 0)
            problems.Add($"{where}: needs roles");
        problems.AddRange(roles.Where(r => !UnitRoles.All.Contains(r)).Select(r => $"{where}: unknown role '{r}'; expected {string.Join(", ", UnitRoles.All)}"));
        if (hasVariant ? dto.Threat is < 1 : dto.Threat is null or < 1)
            problems.Add(hasVariant ? $"{where}: threat must be at least 1, or left out to take the variant's price" : $"{where}: threat must be at least 1");
        if (dto.MinDifficulty is < 1 or > 10)
            problems.Add($"{where}: minDifficulty must be from 1 to 10");
        if (dto.MaxPerForce is < 1)
            problems.Add($"{where}: maxPerForce must be at least 1");
        if (dto.FightingDistance != null && !hasVariant)
            problems.Add($"{where}: only a variant unit takes a fightingDistance");
        CheckDistance(dto.FightingDistance, $"{where}: ", problems);
        problems.AddRange(ModRequirement.Problems(dto.Requires, where));
        return new CatalogueUnit(dto.Id, hasVariant ? ForceUnit.OfVariant(dto.Variant!) : hasImport ? ForceUnit.OfImport(dto.Import!) : dto.Group ?? "", dto.Units, dto.Tier, roles, dto.Threat ?? 0, dto.MinDifficulty, dto.MaxPerForce,
            (dto.Requires ?? []).Select(r => r ?? "").ToList(), dto.FightingDistance)
        {
            UnitTier = dto.UnitTier ?? dto.Tier
        };
    }

    private static bool IsFactor(double value) => value is >= MinFactor and <= MaxFactor;

    private static string FactorRange => FormattableString.Invariant($"from {MinFactor} to {MaxFactor}");

    private static void CheckDistance(double? distance, string where, List<string> problems)
    {
        if (distance is < FightingDistance.Shortest or > FightingDistance.Longest)
            problems.Add(FormattableString.Invariant($"{where}fightingDistance must be from {FightingDistance.Shortest} to {FightingDistance.Longest}"));
    }

    private static void CheckIds(string kind, IEnumerable<string> ids, List<string> problems)
    {
        var seen = new HashSet<string>();
        foreach (var id in ids)
        {
            if (!ContentId.IsValid(id))
                problems.Add($"{kind} '{id}': {ContentId.Rule}");
            else if (!seen.Add(id))
                problems.Add($"{kind} id '{id}' is used twice");
        }
    }

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";
        public bool Plural { get; set; }
        public string? Short { get; set; }
        public string? Holds { get; set; }
        public string? Colour { get; set; }
        public string? Stripe { get; set; }
        public List<string>? Emblem { get; set; }
        public string? EnemyType { get; set; }
        public bool DrawsModdedUnits { get; set; }
        public ByDifficulty? VehicleDamage { get; set; }
        public ByDifficulty? ForceSize { get; set; }
        public Dictionary<string, double>? WeaponDamage { get; set; }
        public double UnitHealth { get; set; } = 1;
        public double? FightingDistance { get; set; }
        public EmploymentDto? Employment { get; set; }
        public OppositionDto? Opposition { get; set; }
        public MarketDto? Market { get; set; }
        public Dictionary<string, string>? Relations { get; set; }
        public Dictionary<string, double>? Recipes { get; set; }
        public List<UnitDto>? Units { get; set; }
        public List<SquadDto>? Squads { get; set; }
    }

    private sealed class EmploymentDto
    {
        public double PayMultiplier { get; set; } = 1;
        public int StandingGain { get; set; }
    }

    private sealed class MarketDto
    {
        public int ExclusiveFromTier { get; set; }
        public List<string>? Offers { get; set; }
    }

    private sealed class OppositionDto
    {
        public int StandingLoss { get; set; }
        public int FailedStandingLoss { get; set; }
        public int? RecoveryDays { get; set; }
    }

    private sealed class UnitDto
    {
        public string Id { get; set; } = "";
        public string? Group { get; set; }
        public string? Variant { get; set; }
        public string? Import { get; set; }
        public int Units { get; set; } = 1;
        public int Tier { get; set; }
        public int? UnitTier { get; set; }
        public List<string>? Roles { get; set; }
        public int? Threat { get; set; }
        public int MinDifficulty { get; set; } = 1;
        public int? MaxPerForce { get; set; }
        public double? FightingDistance { get; set; }
        public List<string?>? Requires { get; set; }
    }

    private sealed class SquadDto
    {
        public string Id { get; set; } = "";
        public List<string>? Tags { get; set; }
        public List<string>? Units { get; set; }
    }
}
