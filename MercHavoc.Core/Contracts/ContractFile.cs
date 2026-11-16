using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Squads;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A parsed contract content file: JSON with a <c>schemaVersion</c>, the board size, pay and enemy scaling, and the
///     factions, employers and templates. Comments are allowed and unknown fields are errors. References between
///     entries are checked here; references to game assets are checked by the game mode.
/// </summary>
public sealed class ContractFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>A contract has at least this many objectives, where its template has as many.</summary>
    public const int MinObjectives = 2;

    /// <summary>
    ///     A contract has at most this many objectives: a template's objectives with a kind, which every contract includes,
    ///     and a required objective of the mission when none of them is required, fit within it.
    /// </summary>
    public const int MaxObjectives = 3;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private ContractFile(ContractContent? content, IReadOnlyList<string> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>The content, or null if the file has problems.</summary>
    public ContractContent? Content { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a contract content file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static ContractFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid contract file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid contract file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported contract file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Pay == null || file.Enemies == null)
            return Failed("pay and enemies are required");

        var errors = new List<string>();
        if (file.BoardSize < 1)
            errors.Add("boardSize must be at least 1");
        var pay = new PayScale(file.Pay.PerDifficulty, file.Pay.BonusPerObjective, file.Pay.RoundTo, Range(file.Pay.SalvageSharePercent));
        if (pay.PerDifficulty < 0 || pay.BonusPerObjective < 0 || pay.RoundTo < 1)
            errors.Add("pay.perDifficulty and pay.bonusPerObjective can't be negative, and pay.roundTo must be at least 1");
        if (pay.SalvageSharePercent.Min < 0 || pay.SalvageSharePercent.Max > 100 || pay.SalvageSharePercent.Min > pay.SalvageSharePercent.Max)
            errors.Add("pay.salvageSharePercent must be a range within 0 to 100");
        var enemies = new EnemyScaling(file.Enemies.SpawnModifierPerDifficulty, file.Enemies.PointLimitModifierPerDifficulty);
        if (enemies.SpawnModifierPerDifficulty < 0 || enemies.PointLimitModifierPerDifficulty < 0)
            errors.Add("enemies modifiers can't be negative");

        var factions = (file.Factions ?? []).Select(f => new TargetFaction(f.Id, f.Name, f.EnemyType, f.Kind)).ToList();
        var employers = (file.Employers ?? [])
            .Select(e => new Employer(e.Id, e.Name, e.PayMultiplier, e.StandingGain, e.StandingLoss, e.Targets ?? [], e.Kind))
            .ToList();
        var templates = (file.Templates ?? []).Select(t => ToTemplate(t, errors)).ToList();

        CheckIds("faction", factions.Select(f => f.Id), errors);
        CheckIds("employer", employers.Select(e => e.Id), errors);
        CheckIds("template", templates.Select(t => t.Id), errors);
        var factionIds = factions.Select(f => f.Id).ToHashSet();
        foreach (var employer in employers)
        {
            if (employer.PayMultiplier <= 0 || employer.StandingGain < 0 || employer.StandingLoss < 0)
                errors.Add($"employer '{employer.Id}': payMultiplier must be positive and standing changes can't be negative");
            errors.AddRange(employer.Targets.Where(t => !factionIds.Contains(t)).Select(t => $"employer '{employer.Id}': unknown target faction '{t}'"));
        }

        foreach (var template in templates)
            errors.AddRange(Check(template, factions, employers).Select(e => $"template '{template.Id}': {e}"));
        if (templates.Count == 0)
            errors.Add("there are no templates");

        return errors.Count > 0
            ? new ContractFile(null, errors)
            : new ContractFile(new ContractContent(file.BoardSize, pay, enemies, employers, factions, templates), []);
    }

    private static IEnumerable<string> Check(ContractTemplate template, IReadOnlyList<TargetFaction> factions, IReadOnlyList<Employer> employers)
    {
        if (template.Mission == "")
            yield return "mission is required";
        if (factions.All(f => f.Id != template.Native))
            yield return $"unknown native faction '{template.Native}'";
        foreach (var target in template.Targets)
        {
            var faction = factions.FirstOrDefault(f => f.Id == target);
            if (faction == null)
                yield return $"unknown target faction '{target}'";
            else if (target != template.Native && faction.EnemyType == null)
                yield return $"target faction '{target}' isn't native to the map and has no enemyType";
        }

        foreach (var id in template.Employers.Where(id => employers.All(e => e.Id != id)))
            yield return $"unknown employer '{id}'";
        if (!employers.Any(e => template.Employers.Contains(e.Id) && e.Targets.Any(template.Targets.Contains)))
            yield return "none of its employers hires against one of its targets";
        if (!template.Objectives.Any(o => o.Required))
            yield return "needs a required objective";
        if (template.Objectives.Select(o => o.Id).Distinct().Count() != template.Objectives.Count)
            yield return "objective ids must be unique";
        var kinds = template.Objectives.Where(o => o.Spec != null).ToList();
        if (kinds.Count + (kinds.Any(o => o.Required) ? 0 : 1) > MaxObjectives)
            yield return $"its objectives with a kind, and a required objective when none of them is required, exceed {MaxObjectives}";
        var placesWithout = from objective in kinds
            from place in new[] { objective.Spec!.Place, objective.Spec.DeliverTo }
            where place is { Kind: ForcePlacementKind.NearObjective } && template.HasNoPlace(place.Target!)
            select $"objective '{objective.Id}': place '{place!.Target}' is a {template.KindName(place.Target!)} objective, which has no place";
        foreach (var problem in placesWithout)
            yield return problem;
        if (kinds.Any(o => o.Spec!.Kind == ObjectiveKind.Destroy) && template.Forces.Count == 0)
            yield return "a destroy objective needs forces that field what it counts";
        if (template.MaxSquadmates is < 0 or > Squad.MaxLancemates)
            yield return $"maxSquadmates must be from 0 to {Squad.MaxLancemates}";
        if (template.Difficulty.Min < 1 || template.Difficulty.Max > 10 || template.Difficulty.Min > template.Difficulty.Max)
            yield return "difficulty must be a range within 1 to 10";
        if (template.Days < 1)
            yield return "days must be at least 1";
        if (template.TimeLimitMinutes is { } limit && (limit.Min < 1 || limit.Min > limit.Max))
            yield return "timeLimitMinutes must be a range from at least 1";
        if (template.BasePay < 0)
            yield return "basePay can't be negative";
    }

    private static void CheckIds(string kind, IEnumerable<string> ids, List<string> errors)
    {
        var seen = new HashSet<string>();
        foreach (var id in ids)
        {
            if (id == "")
                errors.Add($"a {kind} has no id");
            else if (!seen.Add(id))
                errors.Add($"{kind} id '{id}' is used twice");
        }
    }

    private static ContractTemplate ToTemplate(TemplateDto t, List<string> errors)
    {
        var objectives = t.Objectives ?? [];
        var ids = objectives.Select(o => o.Id).ToList();
        return new ContractTemplate(
            t.Id, t.Name, t.Mission, t.Region, t.Map, t.Native, t.Employers ?? [], t.Targets ?? [],
            objectives.Select(o => new ObjectiveOption(o.Id, o.Label, o.Required, Spec(o, ids, $"template '{t.Id}': objective '{o.Id}'", errors))).ToList(),
            Range(t.Difficulty), t.Days, t.TimeLimitMinutes == null ? null : Range(t.TimeLimitMinutes), t.BasePay)
        {
            Forces = t.Forces ?? [],
            MaxSquadmates = t.MaxSquadmates
        };
    }

    // The spec of an objective with a kind, null for one of the mission's own; parameters that don't fit its kind are errors.
    private static ObjectiveSpec? Spec(ObjectiveDto o, IReadOnlyList<string> ids, string entry, List<string> errors)
    {
        var problems = new List<string>();
        ObjectiveSpec? spec = null;
        if (o.Kind != null && o.Label == "")
            problems.Add("an objective with a kind needs a label");
        switch (o.Kind)
        {
            case null:
                if (o.Seconds != null || o.Place != null || o.Radius != null || o.Tag != null || o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("seconds, place, radius, tag, deliverTo and deliverLabel need a kind");
                break;
            case "survive":
                if (o.Seconds is not >= 1)
                    problems.Add("survive needs seconds of at least 1");
                if (o.Place != null || o.Radius != null || o.Tag != null)
                    problems.Add("survive takes no place, radius or tag");
                if (o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("only recover takes deliverTo and deliverLabel");
                spec = ObjectiveSpec.Survive(o.Seconds ?? 0);
                break;
            case "reach":
                var place = Place(o, "place", o.Place, ids, problems);
                if (o.Radius is <= 0)
                    problems.Add("radius must be positive");
                if (o.Seconds != null || o.Tag != null)
                    problems.Add("reach takes no seconds or tag");
                if (o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("only recover takes deliverTo and deliverLabel");
                spec = ObjectiveSpec.Reach(place, o.Radius ?? ObjectiveSpec.DefaultRadius);
                break;
            case "recover":
                var pickUp = Place(o, "place", o.Place, ids, problems);
                var deliverTo = o.DeliverTo == null ? ObjectiveSpec.DefaultDelivery : Place(o, "deliverTo", o.DeliverTo, ids, problems);
                if (string.IsNullOrEmpty(o.DeliverLabel))
                    problems.Add("recover needs a deliverLabel");
                if (o.Radius is <= 0)
                    problems.Add("radius must be positive");
                if (o.Seconds != null || o.Tag != null)
                    problems.Add("recover takes no seconds or tag");
                spec = ObjectiveSpec.Recover(pickUp, o.DeliverLabel ?? "", deliverTo, o.Radius ?? ObjectiveSpec.DefaultRadius);
                break;
            case "destroy":
                if (o.Seconds != null || o.Place != null || o.Radius != null)
                    problems.Add("destroy takes no seconds, place or radius");
                if (o.Tag == "")
                    problems.Add("destroy's tag can't be empty; leave it out to count the force's targets");
                if (o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("only recover takes deliverTo and deliverLabel");
                spec = ObjectiveSpec.Destroy(o.Tag);
                break;
            default:
                problems.Add($"unknown kind '{o.Kind}'; expected survive, reach, destroy or recover");
                break;
        }

        errors.AddRange(problems.Select(p => $"{entry}: {p}"));
        return spec;
    }

    // A place of objective o, given as field; an unknown place, nearPlayer, or nearObjective naming no other objective of
    // the template is a problem, and reads as the spawn sectors.
    private static ForcePlacement Place(ObjectiveDto o, string field, string? at, IReadOnlyList<string> ids, List<string> problems)
    {
        var place = at == null ? null : ForcePlacement.Parse(at);
        if (place == null || place.Kind == ForcePlacementKind.NearPlayer)
            problems.Add($"{o.Kind} needs a {field}: sectors, sector:<name>, waveArea, nearObjective:<id> or nearExtraction, not '{at}'");
        else if (place.Kind == ForcePlacementKind.NearObjective && (place.Target == o.Id || !ids.Contains(place.Target)))
            problems.Add($"{field} '{at}' names no other objective of the template");
        return place ?? ForcePlacement.Sectors;
    }

    private static IntRange Range(RangeDto? range) => range == null ? new IntRange(0, -1) : new IntRange(range.Min, range.Max);

    private static ContractFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public int BoardSize { get; set; }
        public PayDto? Pay { get; set; }
        public EnemiesDto? Enemies { get; set; }
        public List<FactionDto>? Factions { get; set; }
        public List<EmployerDto>? Employers { get; set; }
        public List<TemplateDto>? Templates { get; set; }
    }

    private sealed class PayDto
    {
        public int PerDifficulty { get; set; }
        public int BonusPerObjective { get; set; }
        public int RoundTo { get; set; } = 1;
        public RangeDto? SalvageSharePercent { get; set; }
    }

    private sealed class EnemiesDto
    {
        public double SpawnModifierPerDifficulty { get; set; }
        public double PointLimitModifierPerDifficulty { get; set; }
    }

    private sealed class RangeDto
    {
        public int Min { get; set; }
        public int Max { get; set; }
    }

    private sealed class FactionDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string? EnemyType { get; set; }
        public string Kind { get; set; } = "";
    }

    private sealed class EmployerDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public double PayMultiplier { get; set; } = 1;
        public int StandingGain { get; set; }
        public int StandingLoss { get; set; }
        public List<string>? Targets { get; set; }
        public string Kind { get; set; } = "";
    }

    private sealed class TemplateDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Mission { get; set; } = "";
        public string Region { get; set; } = "";
        public string Map { get; set; } = "";
        public string Native { get; set; } = "";
        public List<string>? Employers { get; set; }
        public List<string>? Targets { get; set; }
        public List<ObjectiveDto>? Objectives { get; set; }
        public RangeDto? Difficulty { get; set; }
        public int Days { get; set; }
        public RangeDto? TimeLimitMinutes { get; set; }
        public int BasePay { get; set; }
        public List<string>? Forces { get; set; }
        public int? MaxSquadmates { get; set; }
    }

    private sealed class ObjectiveDto
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public bool Required { get; set; }
        public string? Kind { get; set; }
        public int? Seconds { get; set; }
        public string? Place { get; set; }
        public double? Radius { get; set; }
        public string? Tag { get; set; }
        public string? DeliverTo { get; set; }
        public string? DeliverLabel { get; set; }
    }
}
