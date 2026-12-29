using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Maps;
using MercHavoc.Core.Worlds;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The parsed contract content: a settings file, JSON with a <c>schemaVersion</c>, the board's rules, pay and enemy scaling,
///     and template files, each with a <c>schemaVersion</c> and <c>templates</c>, read against the factions of the faction
///     files (<see cref="FactionFile" />), the shared word lists (<see cref="WordFile" />), the hand-made maps
///     (<see cref="MapLayoutFile" />) and the strategic map (<see cref="WorldFile" />), which gives a template its sector. Comments are allowed and unknown fields are errors. Template ids are unique across the
///     files. References between entries are checked here, except force recipes (<see cref="Forces.ForceRecipeFile" />);
///     references to game assets are checked by the game mode.
/// </summary>
public sealed class ContractFile
{
    /// <summary>The <c>schemaVersion</c> of the settings file this parser reads.</summary>
    public const int CurrentSchemaVersion = 4;

    /// <summary>The <c>schemaVersion</c> of the template files this parser reads.</summary>
    public const int TemplatesSchemaVersion = 1;

    /// <summary>A contract has at least this many objectives, where its template has as many.</summary>
    public const int MinObjectives = 2;

    /// <summary>
    ///     A contract of a template without stages has at most this many objectives: the template's objectives with a kind,
    ///     which every contract includes, and a required objective of the mission when none of them is required, fit within it.
    /// </summary>
    public const int MaxObjectives = 3;

    /// <summary>A staged template, whose contracts include all its objectives, has at most this many.</summary>
    public const int MaxStagedObjectives = 6;

    private static readonly Regex VarName = new(@"^[A-Za-z][A-Za-z0-9]*\z");

    private static readonly Regex PointName = new(@"^[a-z][a-z0-9-]*\z");

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    internal static readonly JsonSerializer TemplateSerializer =
        JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error, Converters = { new WholeNumberConverter() } });

    private ContractFile(ContractContent? content, IReadOnlyList<string> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>
    ///     The content, with the templates that have no problems; null if the settings file has any. A template with problems
    ///     leaves out only itself, and a template file that can't be read as a whole only its templates.
    /// </summary>
    public ContractContent? Content { get; }

    /// <summary>Problems found in the files, each naming its file, and for a template's, its line and the template.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses the <paramref name="settings" /> file and the template files <paramref name="templates" />, as (name, JSON)
    ///     pairs in the order given, against <paramref name="factions" />, the word lists <paramref name="words" />, the maps
    ///     <paramref name="layouts" /> and the <paramref name="world" />, in which every template's map has a place. Problems are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static ContractFile Parse((string Source, string Json) settings, IEnumerable<(string Source, string Json)> templates,
        IReadOnlyList<Faction> factions, IReadOnlyDictionary<string, IReadOnlyList<string>> words, IReadOnlyList<MapLayout> layouts, World world)
    {
        var errors = new List<string>();
        var parsed = ParseSettings(settings.Json, errors);
        if (errors.Count > 0)
            parsed = null;
        errors = errors.Select(e => $"{settings.Source}: {e}").ToList();

        var read = new List<ContractTemplate>();
        var sources = new Dictionary<string, string>();
        foreach (var (source, json) in templates)
        {
            var fileErrors = new List<string>();
            var entries = ParseEntries(json, fileErrors);
            errors.AddRange(fileErrors.Select(e => $"{source}: {e}"));
            foreach (var entry in entries)
            {
                var problems = new List<string>();
                var template = ParseTemplate(entry, factions, words, layouts, world, problems) with { Source = $"{source}:{LineOf(entry)}" };
                if (sources.TryGetValue(template.Id, out var first))
                    problems.Add($"its id is used twice, first in {first}");
                else if (template.Id != "")
                    sources[template.Id] = template.Source;

                errors.AddRange(problems.Select(p => new TemplateProblem(template, p).Located));
                if (problems.Count == 0)
                    read.Add(template);
            }
        }

        if (read.Count == 0 && errors.Count == 0)
            errors.Add("there are no templates");
        return parsed is { } s
            ? new ContractFile(new ContractContent(s.Board, s.Pay, s.Enemies, factions, read, errors.Count > 0), errors)
            : new ContractFile(null, errors);
    }

    private static (BoardRules Board, PayScale Pay, EnemyScaling Enemies)? ParseSettings(string json, List<string> errors)
    {
        if (Deserialize<FileDto>(json, "contract file", f => f.SchemaVersion, CurrentSchemaVersion, errors) is not { } file)
            return null;
        if (file.Board?.Rings == null || file.Pay == null || file.Enemies == null)
        {
            errors.Add("board.rings, pay and enemies are required");
            return null;
        }

        var board = new BoardRules(file.Board.Rings.Select(r => new BoardRing(r.Offers, r.Days)).ToList(), file.Board.RenewDays);
        if (file.Board.Weights is { } weights)
            board = board with { Weights = new BoardWeights(weights.Holder, weights.Attacker, weights.Target) };
        if (file.Board.Frontline is { } frontline)
            board = board with { Frontline = new BoardFrontline(frontline.Offers, frontline.Days) };
        errors.AddRange(board.Problems());
        var pay = new PayScale(file.Pay.PerDifficulty, file.Pay.BonusPerObjective, file.Pay.RoundTo, Range(file.Pay.SalvageSharePercent))
            { ShareFactor = file.Pay.ShareFactor, RestFactor = file.Pay.RestFactor, ContestedFactor = file.Pay.ContestedFactor, FrontlineFactor = file.Pay.FrontlineFactor };
        if (pay.ContestedFactor <= 0 || pay.FrontlineFactor <= 0)
            errors.Add("pay.contestedFactor and pay.frontlineFactor must be above 0");
        if (pay.ShareFactor is <= 0 or > 1 || pay.RestFactor < 0)
            errors.Add("pay.shareFactor must be above 0 and at most 1, and pay.restFactor can't be negative");
        if (pay.PerDifficulty < 0 || pay.BonusPerObjective < 0 || pay.RoundTo < 1)
            errors.Add("pay.perDifficulty and pay.bonusPerObjective can't be negative, and pay.roundTo must be at least 1");
        if (pay.SalvageSharePercent.Min < 0 || pay.SalvageSharePercent.Max > 100 || pay.SalvageSharePercent.Min > pay.SalvageSharePercent.Max)
            errors.Add("pay.salvageSharePercent must be a range within 0 to 100");
        var enemies = new EnemyScaling(file.Enemies.SpawnModifierPerDifficulty, file.Enemies.PointLimitModifierPerDifficulty);
        if (enemies.SpawnModifierPerDifficulty < 0 || enemies.PointLimitModifierPerDifficulty < 0)
            errors.Add("enemies modifiers can't be negative");
        return (board, pay, enemies);
    }

    // The entries of a file's templates; none, with the problem added, when the file as a whole can't be read.
    private static IReadOnlyList<JToken> ParseEntries(string json, List<string> errors)
    {
        if (Deserialize<TemplatesDto>(json, "contract template file", f => f.SchemaVersion, TemplatesSchemaVersion, errors) == null)
            return [];

        using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
        return JObject.Load(reader).GetValue(nameof(TemplatesDto.Templates), StringComparison.OrdinalIgnoreCase)?.Children().ToList() ?? [];
    }

    // The template of an entry; one with no more than its id, with the problem added, when its fields can't be read.
    private static ContractTemplate ParseTemplate(JToken entry, IReadOnlyList<Faction> factions,
        IReadOnlyDictionary<string, IReadOnlyList<string>> words, IReadOnlyList<MapLayout> layouts, World world, List<string> errors)
    {
        try
        {
            var fields = Fields(entry);
            var template = ToTemplate(fields, words, errors);
            if (template.Layout != null)
                template = OnLayout(template, layouts, errors);
            template = InWorld(template, world, errors);
            template = template with { Briefing = Briefing(fields, template, factions, errors) };
            errors.AddRange(Check(template, factions));
            return template;
        }
        catch (JsonException e)
        {
            errors.Add(OneLine(e));
        }
        catch (OverflowException)
        {
            errors.Add("a number is too large");
        }

        var id = (entry as JObject)?.GetValue(nameof(TemplateDto.Id), StringComparison.OrdinalIgnoreCase) is { Type: JTokenType.String } named ? (string)named! : "";
        return new ContractTemplate(id, "", "", "", "", "", [], [], [], Range(null), 0, null, 0);
    }

    // The template on the map of its layout, whose name is its map's.
    private static ContractTemplate OnLayout(ContractTemplate template, IReadOnlyList<MapLayout> layouts, List<string> errors)
    {
        if (template.Map != "")
            errors.Add("the map of a template with a layout is the layout's; leave map out");
        if (layouts.FirstOrDefault(l => l.Id == template.Layout) is not { } layout)
        {
            errors.Add($"there is no layout '{template.Layout}'");
            return template;
        }

        errors.AddRange(template.Objectives.Select(o => o.Spec == null ? o.Id : o.Spec.Protect?.Structures).Where(id => id != null && !layout.Targets.ContainsKey(id))
            .Select(id => $"the layout '{layout.Id}' has no targets of objective '{id}'"));
        errors.AddRange(from objective in template.Objectives
            where objective.Share != null && layout.Targets.TryGetValue(objective.Id, out var targets) && targets.Count != objective.Share.Count
            select $"objective '{objective.Id}': count {objective.Share!.Count} isn't the {layout.Targets[objective.Id].Count} targets the layout '{layout.Id}' has");
        errors.AddRange(from objective in template.Objectives
            from place in new[] { objective.Spec?.Place, objective.Spec?.DeliverTo }
            where place?.Kind == ForcePlacementKind.Sector && !layout.Sectors.Any(s => string.Equals(s.Name, place.Target, StringComparison.OrdinalIgnoreCase))
            select $"objective '{objective.Id}': the layout '{layout.Id}' has no sector '{place.Target}'");
        if (template.Type == ContractTemplate.ConvoyType && layout.Convoys.Count == 0)
            errors.Add($"the layout '{layout.Id}' has no convoys");
        return template with { Map = layout.Name };
    }

    // The template with the sector its map lies in; one on a layout there isn't has no map to look up.
    private static ContractTemplate InWorld(ContractTemplate template, World world, List<string> errors)
    {
        if (template.Layout != null && template.Map == "")
            return template;
        if (world.SectorOf(template.Map, template.Layout) is { } sector)
            return template with { Region = sector.Name };
        errors.Add($"its {(template.Layout == null ? $"map '{template.Map}'" : $"layout '{template.Layout}'")} has no place on the strategic map");
        return template;
    }

    private static TemplateDto Fields(JToken entry)
    {
        if (entry is not JObject)
            throw new JsonSerializationException("a template must be an object");
        var fields = entry.ToObject<TemplateDto>(TemplateSerializer)!;
        if (new IEnumerable<object?>?[] { fields.Employers, fields.Targets, fields.Objectives, fields.Forces }.Any(list => list?.Contains(null) == true))
            throw new JsonSerializationException("an entry of employers, targets, objectives or forces is empty");
        return fields;
    }

    private static int LineOf(IJsonLineInfo json) => json.LineNumber;

    // The message without the advice Json.NET puts on lines between the problem and its place.
    internal static string OneLine(JsonException e)
    {
        var lines = e.Message.Split('\n').Select(l => l.Trim()).ToList();
        return lines.Count == 1 ? lines[0] : $"{lines[0]} {lines[lines.Count - 1]}";
    }

    private static T? Deserialize<T>(string json, string what, Func<T, int> version, int expected, List<string> errors) where T : class
    {
        try
        {
            var file = JsonConvert.DeserializeObject<T>(json, Settings);
            if (file == null)
                errors.Add($"Invalid {what}: it is empty");
            else if (version(file) != expected)
                errors.Add($"Unsupported {what} schemaVersion {version(file)}; expected {expected}");
            else
                return file;
        }
        catch (JsonException e)
        {
            errors.Add($"Invalid {what}: {OneLine(e)}");
        }

        return null;
    }

    // The words each var can stand for.
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Vars(Dictionary<string, JToken>? vars,
        IReadOnlyDictionary<string, IReadOnlyList<string>> lists, List<string> errors)
    {
        var read = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var (name, value) in vars ?? [])
        {
            var entry = $"var '{name}'";
            if (!VarName.IsMatch(name))
                errors.Add($"{entry}: a name is letters and digits, starting with a letter");
            if (BriefingText.Placeholders.Contains(name))
                errors.Add($"{entry}: {{{name}}} is a placeholder of every contract");

            var words = value.Type switch
            {
                JTokenType.String => [(string)value!],
                JTokenType.Array when value.All(t => t.Type == JTokenType.String) => value.Select(t => (string)t!).ToList(),
                _ => new List<string>()
            };
            if (value.Type == JTokenType.String && words[0].StartsWith("@"))
            {
                if (lists.TryGetValue(words[0].Substring(1), out var list))
                    words = list.ToList();
                else
                    errors.Add($"{entry}: there is no word list '{words[0]}'");
            }
            else if (words.Count == 0)
                errors.Add($"{entry}: must be a word, a list of words or \"@list\"");
            else if (!words.All(WordFile.IsWord))
                errors.Add($"{entry}: {WordFile.WordRule}");
            read[name] = words;
        }

        return read;
    }

    private static IReadOnlyList<BriefingLine> Briefing(TemplateDto dto, ContractTemplate template, IReadOnlyList<Faction> factions, List<string> errors)
    {
        var dtos = dto.Briefing ?? [];
        if (dtos.Count == 0)
            return [];

        var known = BriefingCondition.Known(template, factions);
        var placeholders = BriefingText.Placeholders.Concat(template.Vars.Keys).ToList();
        var lines = new List<BriefingLine>();
        var problems = new List<string>();
        for (var l = 0; l < dtos.Count; l++)
        {
            var lineErrors = new List<string>();
            if (dtos[l].ToLine(known, placeholders, lineErrors) is { } line)
                lines.Add(line);
            problems.AddRange(lineErrors.Select(e => $"briefing line {l + 1}: {e}"));
        }

        if (problems.Count == 0 && !lines.Any(l => l.IsFallback))
            problems.Add($"briefing needs {BriefingLine.FallbackRule}");
        errors.AddRange(problems);
        return lines;
    }

    private static IEnumerable<string> Check(ContractTemplate template, IReadOnlyList<Faction> factions)
    {
        if (template.Id == "")
            yield return "id is required";
        if (template.Name.IndexOfAny(['{', '}']) >= 0)
            yield return "name takes no placeholders";
        var placeholders = BriefingText.Always.Concat(template.Vars.Keys).ToList();
        var texts = from objective in template.Objectives
            from text in new (string Field, string? Text)[]
            {
                ("label", objective.Label), ("label", objective.Spec?.DeliverLabel), ("prompt", objective.Spec?.Prompt), ("notice", objective.Notice)
            }
            from e in BriefingText.Problems(text.Text ?? "", placeholders)
            select $"objective '{objective.Id}': {text.Field}: {e}";
        foreach (var problem in texts)
            yield return problem;
        if (template.Mission == "")
            yield return "mission is required";
        if (factions.All(f => f.Id != template.Native))
            yield return $"unknown native faction '{template.Native}'";
        foreach (var target in template.Targets)
        {
            var faction = factions.FirstOrDefault(f => f.Id == target);
            if (faction == null)
                yield return $"unknown target faction '{target}'";
            else if (target != template.Native && faction.EnemyType == null && !faction.FieldsVariants)
                yield return $"target faction '{target}' isn't native to the map and has neither an enemyType nor variant units";
        }

        foreach (var id in template.Employers)
        {
            var employer = factions.FirstOrDefault(f => f.Id == id);
            if (employer == null)
                yield return $"unknown employer '{id}'";
            else if (!employer.IsEmployer)
                yield return $"faction '{id}' doesn't hire the outfit (it has no employment)";
        }

        if (!factions.Any(f => f.IsEmployer && template.Employers.Contains(f.Id) && template.Targets.Any(f.IsHostileTo)))
            yield return "none of its employers is hostile to one of its targets";
        if (template.Type == "")
            yield return $"needs a type: {string.Join(", ", ContractTemplate.MissionTypes)}";
        else if (!ContractTemplate.MissionTypes.Contains(template.Type))
            yield return $"unknown type '{template.Type}'; expected {string.Join(", ", ContractTemplate.MissionTypes)}";
        foreach (var problem in CheckAllies(template, factions))
            yield return problem;
        if (template.Recipe == "")
            yield return "recipe can't be empty; leave it out for the type's";
        if (template.AsMade != null && string.IsNullOrWhiteSpace(template.AsMade))
            yield return "asMade needs a reason; leave it out for a map that can be turned";
        if (template.Site is { } site && (site.X <= 0 || site.Y <= 0))
            yield return "site needs an x and a y above 0";
        foreach (var problem in CheckPoints(template.Points))
            yield return problem;
        var lacking = from objective in template.Objectives
            from lacks in new[] { objective.ToSite ? new ForcePlacement(ForcePlacementKind.Site) : null, objective.Spec?.Place, objective.Spec?.DeliverTo, objective.Spec?.Escort?.To }
                .Select(template.Lacks).Where(l => l != null).Distinct()
            select $"objective '{objective.Id}' names {lacks}, which the template doesn't have";
        foreach (var problem in lacking)
            yield return problem;
        if (template.Objectives.Count(o => o.ToSite) > 1)
            yield return "has more than one escortTo";
        foreach (var objective in template.Objectives.Where(o => o.ToSite && o.Stage > 1))
            yield return $"objective '{objective.Id}': an escort can only be in stage 1";
        if (!template.Objectives.Any(o => o.Required))
            yield return "needs a required objective";
        if (template.Objectives.Select(o => o.Id).Distinct().Count() != template.Objectives.Count)
            yield return "objective ids must be unique";
        var kinds = template.Objectives.Where(o => o.Spec is { Rest: null }).ToList();
        foreach (var problem in CheckShares(template))
            yield return problem;
        if (template.IsStaged)
            foreach (var problem in CheckStages(template))
                yield return problem;
        else if (kinds.Count + (kinds.Any(o => o.Required) ? 0 : 1) > MaxObjectives)
            yield return $"its objectives with a kind, and a required objective when none of them is required, exceed {MaxObjectives}";
        var placesWithout = from objective in kinds
            from place in new[] { objective.Spec!.Place, objective.Spec.DeliverTo }
            where place is { Kind: ForcePlacementKind.NearObjective }
            let problem = template.HasNoPlace(place.Target!) ? $"is a {template.KindName(place.Target!)} objective, which has no place"
                : template.Objectives.Any(o => o.Id == place.Target && o.Spec != null && o.Stage > objective.Stage) ? "is an objective of a later stage, which has no place yet"
                : null
            where problem != null
            select $"objective '{objective.Id}': place '{place.Target}' {problem}";
        foreach (var problem in placesWithout)
            yield return problem;
        foreach (var problem in kinds.Where(o => o.Spec!.Protect != null).SelectMany(o => CheckHold(template, o, o.Spec!.Protect!)))
            yield return problem;
        foreach (var problem in kinds.Where(o => o.Spec!.Escort != null).SelectMany(o => CheckEscort(template, o, o.Spec!.Escort!)))
            yield return problem;
        foreach (var tag in kinds.Where(o => o.Spec is { Kind: ObjectiveKind.Destroy, Tag: not null }).GroupBy(o => o.Spec!.Tag)
                     .Where(g => g.Select(o => o.Spec!.Reveal).Distinct().Count() > 1).Select(g => g.Key))
            yield return $"its destroy objectives of tag '{tag}' must have the same reveal";
        if (kinds.Any(o => o.Spec!.CountsUnits) && template.Forces.Count == 0 && template.Recipe == ContractTemplate.NoRecipe)
            yield return $"a {(kinds.Any(o => o.Spec!.Kind == ObjectiveKind.Destroy) ? "destroy" : "spare")} objective needs forces or a recipe that field what it counts";
        if (template.MaxSquadmates is < 0)
            yield return "maxSquadmates can't be negative";
        foreach (var objective in kinds.Where(o => o.Spec!.Protect is { UntilCleared: true } && template.Forces.Count == 0))
            yield return $"objective '{objective.Id}': until cleared needs forces, since only a finite force can be cleared";
        if (template.Difficulty.Min < 1 || template.Difficulty.Max > 10 || template.Difficulty.Min > template.Difficulty.Max)
            yield return "difficulty must be a range within 1 to 10";
        if (template.Days < 1)
            yield return "days must be at least 1";
        if (template.TimeLimitMinutes is { } limit && (limit.Min < 1 || limit.Min > limit.Max))
            yield return "timeLimitMinutes must be a range from at least 1";
        if (template.BasePay < 0)
            yield return "basePay can't be negative";
    }

    // A frontline template has allies, from employers with vehicles of their own, and a way of points no longer than its stages.
    private static IEnumerable<string> CheckAllies(ContractTemplate template, IReadOnlyList<Faction> factions)
    {
        var counting = template.Objectives.Where(o => o.Spec?.Kind == ObjectiveKind.Allies).ToList();
        if (template.Allies is not { } allies)
        {
            if (template.Type == ContractTemplate.FrontlineType)
                yield return "a frontline contract needs allies";
            foreach (var objective in counting)
                yield return $"objective '{objective.Id}': the template has no allies to bring through";
            yield break;
        }

        if (template.Type != ContractTemplate.FrontlineType)
            yield return "only a frontline contract has allies";
        if (allies.Share is <= 0 or > 1)
            yield return "allies: share must be above 0 and at most 1";
        if (allies.Count.Min < 1 || allies.Count.Max > AllyTerms.MaxCount || allies.Count.Min > allies.Count.Max)
            yield return $"allies: count must be the fewest and the most, [min, max] within 1 to {AllyTerms.MaxCount}";
        var stages = template.Objectives.Select(o => o.Stage).DefaultIfEmpty(1).Max();
        if (allies.Way.Count < 1 || allies.Way.Count > stages + 1)
            yield return $"allies: way must be 1 to {stages + 1} points, where they start and one for each stage";
        foreach (var name in allies.Way.Where(name => template.Points.All(p => p.Name != name)).Distinct())
            yield return $"allies: there is no point '{name}'";
        foreach (var employer in template.Employers.Where(id => factions.Any(f => f.Id == id && !f.FieldsVariants)))
            yield return $"allies: employer '{employer}' has no vehicles of its own to send";
        if (counting.Count > 1)
            yield return "has more than one allies objective";
    }

    // Each point has a name of its own and a place.
    private static IEnumerable<string> CheckPoints(IReadOnlyList<ContractPoint> points)
    {
        foreach (var point in points.Where(p => !PointName.IsMatch(p.Name)))
            yield return $"point '{point.Name}': a name is small letters, digits and hyphens, starting with a letter";
        foreach (var name in points.GroupBy(p => p.Name).Where(g => g.Count() > 1).Select(g => g.Key))
            yield return $"point '{name}': its name is used twice";
        foreach (var point in points.Where(p => p.Place is not { X: > 0, Y: > 0 }))
            yield return $"point '{point.Name}' needs an x and a y above 0";
    }

    // The unit an objective holds must have arrived, and its guns leave it room to.
    private static IEnumerable<string> CheckHold(ContractTemplate template, ObjectiveOption hold, ProtectTerms terms)
    {
        if (terms.Unit is { } unit && !template.Objectives.Any(o => o.Id == unit && o is { ToSite: true, Required: true } && o.Stage < hold.Stage))
            yield return $"objective '{hold.Id}': unit '{unit}' must name a required objective of an earlier stage with escortTo";
        if (template.Site is { } site && template.Objectives.Any(o => o.ToSite) &&
            terms.Guns?.Any(g => Math.Sqrt(Math.Pow(g.X - site.X, 2) + Math.Pow(g.Y - site.Y, 2)) < SiteTurrets.EscortClearance) == true)
            yield return $"objective '{hold.Id}': guns must stand at least {SiteTurrets.EscortClearance} from the site, where the escort stops";
    }

    // Escorted units walk from the start or once the work they are stranded at is done, and an objective for another's
    // units counts those that objective fields.
    private static IEnumerable<string> CheckEscort(ContractTemplate template, ObjectiveOption escort, EscortTerms terms)
    {
        if (escort.Stage > 1)
            yield return $"objective '{escort.Id}': an escort can only be in stage 1";
        if (terms.Of is not { } of)
        {
            foreach (var problem in CheckStranded(template, escort, terms))
                yield return problem;
            yield break;
        }

        if (terms.Count == 0)
            yield return $"objective '{escort.Id}': of '{of}' must name an escort objective of the same stage that has a variant";
        else if (terms.Need > terms.Count)
            yield return $"objective '{escort.Id}': need must be from 1 to the {terms.Count} units of '{of}'";
    }

    // The pieces beyond a share are a bonus objective of its stage, which names it; a contract has one pay per piece.
    private static IEnumerable<string> CheckShares(ContractTemplate template)
    {
        var rests = template.Objectives.Where(o => o.Spec?.Rest != null).ToList();
        if (rests.Count > 1)
            yield return "has more than one rest objective";
        foreach (var rest in rests)
        {
            var of = template.Objectives.FirstOrDefault(o => o.Id == rest.Spec!.Rest!.Of && o.Share != null);
            if (of == null)
                yield return $"objective '{rest.Id}': of '{rest.Spec!.Rest!.Of}' must name an objective of the mission with a count and need";
            else if (of.Stage != rest.Stage)
                yield return $"objective '{rest.Id}' must be in the same stage as '{of.Id}'";
        }

        foreach (var shared in template.Objectives.Where(o => o.Share != null && rests.All(r => r.Spec!.Rest!.Of != o.Id)))
            yield return $"objective '{shared.Id}' needs a rest objective of it, which pays the pieces beyond its need";
    }

    // Stranded units wait at a required work of their stage, away from their destination, where they would be home at once.
    private static IEnumerable<string> CheckStranded(ContractTemplate template, ObjectiveOption escort, EscortTerms terms)
    {
        if (terms.Stranded is not { } work)
            yield break;
        var at = template.Objectives.FirstOrDefault(o => o.Id == work && o.Required && o.Stage == escort.Stage && o.Spec?.Kind == ObjectiveKind.Work);
        if (at == null)
            yield return $"objective '{escort.Id}': stranded '{work}' must name a required work objective of its stage";
        else if ((at.Spec!.Place ?? ForcePlacement.Sectors) == terms.Destination)
            yield return $"objective '{escort.Id}': stranded '{work}' must not be at its destination, where its units would be home at once";
    }

    // Every stage starts once the required objectives of the one before are done, so each but the last needs one, and the
    // mission passes a stage without objectives at once.
    private static IEnumerable<string> CheckStages(ContractTemplate template)
    {
        if (template.Objectives.Count > MaxStagedObjectives)
            yield return $"its {template.Objectives.Count} objectives exceed {MaxStagedObjectives}";
        var last = template.Objectives.Max(o => o.Stage);
        foreach (var stage in Enumerable.Range(1, last - 1).Where(s => !template.Objectives.Any(o => o.Stage == s && o.Required)))
            yield return $"stage {stage} needs a required objective, as every stage before the last does";
        foreach (var objective in template.Objectives.Where(o => o.Stage > 1 && o.Spec?.Protect?.Structures != null))
            yield return $"objective '{objective.Id}': structures can be protected only in stage 1";
        // The mission is completed as soon as such a stage starts, which completes a protect or spare objective.
        if (!template.Objectives.Any(o => o.Stage == last && o.Required))
            foreach (var objective in template.Objectives.Where(o => o.Stage == last && o.Spec is { Kind: ObjectiveKind.Protect or ObjectiveKind.Spare or ObjectiveKind.Allies }))
                yield return $"objective '{objective.Id}': a last stage without a required objective takes no {template.KindName(objective.Id)}";
    }

    private static ContractTemplate ToTemplate(TemplateDto t, IReadOnlyDictionary<string, IReadOnlyList<string>> words, List<string> errors)
    {
        var objectives = t.Objectives ?? [];
        var ids = objectives.Select(o => o.Id).ToList();
        if (t.Points is { } points && (points.Count is 0 or > ContractPoint.MaxPoints || points.Contains(null)))
            errors.Add($"points must be 1 to {ContractPoint.MaxPoints} points, each a name, an x and a y");
        return new ContractTemplate(
            t.Id, t.Name, t.Mission, "", t.Map, t.Native, t.Employers ?? [], t.Targets ?? [],
            WithShares(WithEscortedUnits(objectives.Select(o => ToOption(o, ids, errors)).ToList())),
            Range(t.Difficulty), t.Days, t.TimeLimitMinutes == null ? null : Range(t.TimeLimitMinutes), t.BasePay)
        {
            Forces = t.Forces ?? [],
            MaxSquadmates = t.MaxSquadmates,
            Type = t.Type ?? "",
            Recipe = t.Recipe,
            Vars = Vars(t.Vars, words, errors),
            AsMade = t.AsMade,
            Site = t.Site == null ? null : new ContractSite(t.Site.X, t.Site.Y),
            Points = (t.Points ?? []).OfType<PointDto>().Select(p => new ContractPoint(p.Name ?? "", new ContractSite(p.X, p.Y))).ToList(),
            Layout = t.Layout,
            Allies = t.Allies is { } a ? new AllyTerms(a.Share, a.Count is { Count: 2 } c ? new IntRange(c[0], c[1]) : Range(null), a.Way ?? []) : null
        };
    }

    // An escort objective for another's units takes that objective's variant, count and destination; one that names no
    // escort objective of its stage with a variant keeps a count of 0, which the template's check reports.
    private static List<ObjectiveOption> WithEscortedUnits(List<ObjectiveOption> objectives) =>
        objectives.Select(o => o.Spec?.Escort is { Of: { } of } terms &&
                               objectives.FirstOrDefault(f => f.Id == of && f.Stage == o.Stage && f.Spec?.Escort is { Of: null }) is { } fielding
            ? o with { Spec = o.Spec with { Escort = fielding.Spec!.Escort! with { Need = terms.Need, Of = of } } }
            : o).ToList();

    // A rest objective takes the share of the objective it names; one that names none keeps an empty one, which the
    // template's check reports.
    private static List<ObjectiveOption> WithShares(List<ObjectiveOption> objectives) =>
        objectives.Select(o => o.Spec?.Rest is { } rest && objectives.FirstOrDefault(f => f.Id == rest.Of)?.Share is { } share
            ? o with { Spec = o.Spec with { Rest = rest with { Share = share } } }
            : o).ToList();

    internal static ObjectiveOption ToOption(ObjectiveDto o, IReadOnlyList<string> ids, List<string> errors)
    {
        var entry = $"objective '{o.Id}'";
        var notice = string.IsNullOrWhiteSpace(o.Notice) ? null : o.Notice;
        var stage = Math.Min(Math.Max(o.Stage, 1), ContractTemplate.MaxStages);
        if (stage != o.Stage)
            errors.Add($"{entry}: stage must be from 1 to {ContractTemplate.MaxStages}");
        else if (notice != null && stage == 1)
            errors.Add($"{entry}: a notice is shown as a stage starts, so stage 1 takes none");
        if (o.EscortTo is not (null or "site"))
            errors.Add($"{entry}: escortTo must be site, not '{o.EscortTo}'");
        else if (o.EscortTo != null && o.Kind != null)
            errors.Add($"{entry}: escortTo is for an escort of the mission, which has no kind");
        return new ObjectiveOption(o.Id, o.Label, o.Required, Spec(o, ids, entry, errors))
            { Stage = stage, Notice = notice, ToSite = o.EscortTo != null, Share = Share(o, entry, errors) };
    }

    // The share of one of the mission's own objectives, null for all of it.
    private static ObjectiveShare? Share(ObjectiveDto o, string entry, List<string> errors)
    {
        if (o.Kind != null || (o.Count == null && o.Need == null))
            return null;
        if (o.Count == null || o.Need == null)
            errors.Add($"{entry}: an objective of the mission takes count and need together");
        else if (o.Need < 1 || o.Need >= o.Count)
            errors.Add($"{entry}: need must be at least 1 and less than its count");
        if (!o.Required)
            errors.Add($"{entry}: only a required objective of the mission takes a count and need");
        return new ObjectiveShare(o.Count ?? 0, o.Need ?? 0);
    }

    // The spec of an objective with a kind, null for one of the mission's own; parameters that don't fit its kind are errors.
    private static ObjectiveSpec? Spec(ObjectiveDto o, IReadOnlyList<string> ids, string entry, List<string> errors)
    {
        var problems = new List<string>();
        ObjectiveSpec? spec = null;
        if (o.Kind != null && o.Label == "")
            problems.Add("an objective with a kind needs a label");
        if (o.Within != null && o.Kind is not ("reach" or "destroy" or "recover" or "work" or "escort"))
            problems.Add("within needs kind reach, destroy, recover, work or escort");
        if (o.Within is < 1)
            problems.Add("within must be seconds of at least 1");
        var takes = o.Kind switch { "reach" => o.Seconds ?? 0, "work" => (o.Sites ?? 1) * (o.Seconds ?? 0), _ => 0 };
        if (o.Within >= 1 && o.Within <= takes)
            problems.Add($"within must be more than the {takes} seconds it takes");
        if (o.Clear != null && o.Kind != "reach")
            problems.Add("clear needs kind reach");
        if (o.Prompt != null && o.Kind != "work")
            problems.Add("prompt needs kind work");
        if (o.Need != null && o.Kind is not (null or "destroy" or "escort"))
            problems.Add("need is for kind destroy or escort, or an objective of the mission");
        if (o.Reveal != null && o.Kind != "destroy")
            problems.Add("reveal needs kind destroy");
        else if ((o.Need != null || o.Reveal != null) && o.Kind == "destroy" && string.IsNullOrEmpty(o.Tag))
            problems.Add("need and reveal need a tag");
        if (o.Kind != null && o.Need is < 1)
            problems.Add("need must be at least 1");
        if (o.Reveal is { FromDifficulty: < 1 or > 10 })
            problems.Add("reveal.fromDifficulty must be from 1 to 10");
        if (o.Reveal is { Within: <= 0 })
            problems.Add("reveal.within must be positive");
        if (o.Sites != null && o.Kind is not ("protect" or "work"))
            problems.Add("sites need kind protect or work");
        if (o.Find != null && o.Kind != "work")
            problems.Add("find needs kind work");
        else if (o.Find == true && o.Sites is not >= 2)
            problems.Add("find needs at least 2 sites to search");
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
                if (o.Seconds is < 1)
                    problems.Add("seconds must be at least 1");
                if (o.Clear == true && o.Seconds == null)
                    problems.Add("clear stops the seconds of a reach, so it needs some");
                if (o.Tag != null)
                    problems.Add("reach takes no tag");
                if (o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("only recover takes deliverTo and deliverLabel");
                spec = ObjectiveSpec.Reach(place, o.Radius ?? ObjectiveSpec.DefaultRadius) with { Seconds = o.Seconds ?? 0, Clear = o.Clear == true };
                break;
            case "work":
                var spots = Place(o, "place", o.Place, ids, problems);
                if (o.Sites is < 1 or > ObjectiveSpec.MaxSpots)
                    problems.Add($"sites must be from 1 to {ObjectiveSpec.MaxSpots}");
                if (o.Seconds is < 0)
                    problems.Add("seconds can't be negative");
                if (o.Radius != null || o.Tag != null)
                    problems.Add("work takes no radius or tag");
                if (o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("only recover takes deliverTo and deliverLabel");
                spec = ObjectiveSpec.Work(spots, o.Sites ?? 1, o.Seconds ?? 0, string.IsNullOrWhiteSpace(o.Prompt) ? null : o.Prompt) with { Find = o.Find == true };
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
                spec = ObjectiveSpec.Destroy(o.Tag) with { Need = o.Need, Reveal = o.Reveal == null ? null : new MarkReveal(o.Reveal.FromDifficulty, o.Reveal.Within) };
                break;
            case "spare":
                if (o.Seconds != null || o.Place != null || o.Radius != null || o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("spare takes no seconds, place, radius, deliverTo or deliverLabel");
                if (string.IsNullOrEmpty(o.Tag))
                    problems.Add("spare needs a tag");
                if (o.Required)
                    problems.Add("spare can only be a bonus objective");
                var losses = o.Lose switch { null => 1, { Type: JTokenType.Integer } n => (int)n, _ => 0 };
                if (losses < 1)
                    problems.Add($"lose must be a number of at least 1, not '{o.Lose}'");
                spec = ObjectiveSpec.Spare(o.Tag ?? "", losses);
                break;
            case "allies":
                if (o.Seconds != null || o.Place != null || o.Radius != null || o.Tag != null || o.Lose != null || o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("allies takes no seconds, place, radius, tag, lose, deliverTo or deliverLabel");
                if (o.Required)
                    problems.Add("allies can only be a bonus objective");
                spec = ObjectiveSpec.BringAllies(1);
                break;
            case "protect":
                spec = Protect(o, ids, problems);
                break;
            case "escort":
                spec = Escort(o, problems);
                break;
            case "rest":
                if (o.Seconds != null || o.Place != null || o.Radius != null || o.Tag != null || o.DeliverTo != null || o.DeliverLabel != null)
                    problems.Add("rest takes no seconds, place, radius, tag, deliverTo or deliverLabel");
                if (string.IsNullOrEmpty(o.Of))
                    problems.Add("rest needs of, the objective of the mission it goes on with");
                if (o.Required)
                    problems.Add("rest can only be a bonus objective");
                spec = ObjectiveSpec.Beyond(new RestTerms(o.Of ?? "", new ObjectiveShare(0, 0)));
                break;
            default:
                problems.Add($"unknown kind '{o.Kind}'; expected survive, reach, destroy, recover, protect, work, spare, escort, rest or allies");
                break;
        }

        if (o.Kind != "protect" && ProtectParameters(o).ToList() is { Count: > 0 } named)
            problems.Add($"{string.Join(", ", named)} need kind protect");
        if (o.Kind != "escort" && (o.Variant != null || o.To != null || o.Stranded != null || o.Hull != null || o.Column != null || o.ByDifficulty != null))
            problems.Add("variant, to, stranded, hull, column and byDifficulty need kind escort");
        if (o.Count != null && o.Kind is not (null or "escort"))
            problems.Add("count is for kind escort or an objective of the mission");
        if (o.Of != null && o.Kind is not ("escort" or "rest"))
            problems.Add("of needs kind escort or rest");
        errors.AddRange(problems.Select(p => $"{entry}: {p}"));
        return spec == null ? null : spec with { Within = o.Within };
    }

    // A place of objective o, given as field; an unknown place, one no objective takes, or nearObjective naming no other objective of
    // the template is a problem, and reads as the spawn sectors.
    private static ForcePlacement Place(ObjectiveDto o, string field, string? at, IReadOnlyList<string> ids, List<string> problems)
    {
        var place = at == null ? null : ForcePlacement.Parse(at);
        if (place is not { TakesObjectives: true })
            problems.Add($"{o.Kind} needs a {field}: sectors, sector:<name>, waveArea, nearObjective:<id>, nearExtraction, site, points or point:<name>, not '{at}'");
        else if (place.Kind == ForcePlacementKind.NearObjective && (place.Target == o.Id || !ids.Contains(place.Target)))
            problems.Add($"{field} '{at}' names no other objective of the template");
        return place ?? ForcePlacement.Sectors;
    }

    private static IEnumerable<string> ProtectParameters(ObjectiveDto o)
    {
        if (o.Structures != null)
            yield return "structures";
        if (o.Unit != null)
            yield return "unit";
        if (o.Health != null)
            yield return "health";
        if (o.Lose != null && o.Kind != "spare")
            yield return "lose";
        if (o.Until != null)
            yield return "until";
        if (o.Turrets != null)
            yield return "turrets";
        if (o.Artillery != null)
            yield return "artillery";
        if (o.Guns != null)
            yield return "guns";
    }

    // Built sites (sites, place, health), a mission objective's structures or an escort's unit; lose any (default), all or n;
    // until seconds or cleared, which a required one needs, since only the mission's completion completes one without.
    private static ObjectiveSpec Protect(ObjectiveDto o, IReadOnlyList<string> ids, List<string> problems)
    {
        if ((o.Sites == null ? 0 : 1) + (o.Structures == null ? 0 : 1) + (o.Unit == null ? 0 : 1) != 1)
            problems.Add("protect needs either sites, structures or a unit");
        if (o.Sites is < 1 or > ProtectTerms.MaxSites)
            problems.Add($"sites must be from 1 to {ProtectTerms.MaxSites}");
        if (o.Structures is { } structures && (structures == "" || ids.Contains(structures)))
            problems.Add($"structures '{structures}' must name a mission objective the template doesn't list");
        ForcePlacement? place = null;
        if (o.Structures != null && (o.Place != null || o.Health != null))
            problems.Add("structures take no place or health");
        else if (o.Unit != null && (o.Place != null || o.Health != null || o.Lose != null))
            problems.Add("a unit takes no place, health or lose");
        else if (o.Place != null)
            place = Place(o, "place", o.Place, ids, problems);
        if (o.Health is <= 0)
            problems.Add("health must be positive");
        if (o.Seconds != null || o.Radius != null || o.Tag != null || o.DeliverTo != null || o.DeliverLabel != null)
            problems.Add("protect takes no seconds, radius, tag, deliverTo or deliverLabel");

        int? losses = 1;
        switch (o.Lose)
        {
            case null:
                break;
            case { Type: JTokenType.String } any when (string?)any == "any":
                break;
            case { Type: JTokenType.String } all when (string?)all == "all":
                losses = null;
                break;
            case { Type: JTokenType.Integer } n when (int)n >= 1:
                losses = (int)n;
                if (o.Sites is { } sites && losses > sites)
                    problems.Add($"lose {losses} is more than its {sites} sites");
                break;
            default:
                problems.Add($"lose must be any, all or a number of at least 1, not '{o.Lose}'");
                break;
        }

        int? seconds = null;
        var cleared = false;
        switch (o.Until)
        {
            case null when o.Required:
                problems.Add("a required protect objective needs until: seconds or cleared");
                break;
            case null:
                break;
            case { Type: JTokenType.String } until when (string?)until == "cleared":
                cleared = true;
                break;
            case { Type: JTokenType.Integer } n when (int)n >= 1:
                seconds = (int)n;
                break;
            default:
                problems.Add($"until must be seconds of at least 1 or cleared, not '{o.Until}'");
                break;
        }

        var terms = new ProtectTerms(o.Sites ?? 0, o.Structures, o.Health ?? ProtectTerms.DefaultHealth, losses, seconds, cleared,
            Fixtures("turrets", o.Turrets, SiteTurrets.MaxTurrets, problems), Fixtures("artillery", o.Artillery, SiteArtillery.MaxArtillery, problems))
        {
            Unit = o.Unit,
            Guns = o.Guns?.OfType<SiteDto>().Select(g => new ContractSite(g.X, g.Y)).ToList()
        };
        if (o.Guns is { } guns && (guns.Count is 0 or > ProtectTerms.MaxGuns || guns.Any(g => g is not { X: > 0, Y: > 0 })))
            problems.Add($"guns must be 1 to {ProtectTerms.MaxGuns} points, each an x and a y above 0");
        return ObjectiveSpec.Protecting(terms, place);
    }

    // Units of a variant (count, default 1; need, default all) to the extraction (default) or the site, or as a column to
    // the end of the map's route, or of another escort objective's units with a need of its own.
    private static ObjectiveSpec Escort(ObjectiveDto o, List<string> problems)
    {
        if (o.Seconds != null || o.Place != null || o.Radius != null || o.Tag != null || o.DeliverTo != null || o.DeliverLabel != null)
            problems.Add("escort takes no seconds, place, radius, tag, deliverTo or deliverLabel");
        if (o.Of != null)
        {
            if (o.Variant != null || o.Count != null || o.To != null || o.Stranded != null || o.Hull != null || o.Column != null || o.ByDifficulty != null)
                problems.Add("of takes no variant, count, to, stranded, hull, column or byDifficulty");
            return ObjectiveSpec.Escorting(new EscortTerms("", 0, Need: o.Need) { Of = o.Of });
        }

        if (string.IsNullOrEmpty(o.Variant))
            problems.Add("escort needs a variant or of");
        var count = o.Count ?? 1;
        if (count is < 1 or > EscortTerms.MaxUnits)
            problems.Add($"count must be from 1 to {EscortTerms.MaxUnits}");
        else if (o.Need > count)
            problems.Add("need must be from 1 to its count");
        var to = o.To == null ? null : ForcePlacement.Parse(o.To);
        if (o.To != null && to?.Kind is not (ForcePlacementKind.NearExtraction or ForcePlacementKind.Site))
            problems.Add($"to must be nearExtraction or site, not '{o.To}'");
        if (o.Hull is <= 0 or > 1)
            problems.Add("hull must be above 0 and at most 1");
        if (o.Column == true && (o.To != null || o.Stranded != null))
            problems.Add("a column takes no to or stranded: it drives the map's route to its end");
        return ObjectiveSpec.Escorting(new EscortTerms(o.Variant ?? "", count, to, o.Need)
            { Stranded = o.Stranded, Hull = o.Hull, Column = o.Column == true, ByDifficulty = Choices(o.ByDifficulty, problems) });
    }

    // What an escort's units are fielded as by difficulty: each a range within 1 to 10 (either bound optional) and a
    // variant, weapons or both; no two ranges overlap.
    private static IReadOnlyList<EscortChoice>? Choices(List<EscortChoiceDto?>? choices, List<string> problems)
    {
        if (choices == null)
            return null;
        var read = choices.OfType<EscortChoiceDto>().ToList();
        if (read.Count < choices.Count || read.Any(c => c.Variant == null && c.Weapons == null))
            problems.Add("byDifficulty: each needs a variant or weapons");
        var parsed = read.Select(c => new EscortChoice(new IntRange(c.Difficulty?.Min ?? 1, c.Difficulty?.Max ?? 10), c.Variant, c.Weapons == true)).ToList();
        if (read.Any(c => c.Difficulty is not { Min: >= 1, Max: <= 10 } range || range.Min > range.Max))
            problems.Add("byDifficulty: each difficulty must be a range within 1 to 10");
        else if (Overlap(parsed.Select(c => c.Difficulty)))
            problems.Add("byDifficulty: the difficulty ranges must not overlap");
        return parsed;
    }

    private static bool Overlap(IEnumerable<IntRange> ranges)
    {
        var ordered = ranges.OrderBy(r => r.Min).ToList();
        return ordered.Skip(1).Where((range, i) => range.Min <= ordered[i].Max).Any();
    }

    // A fixture count (turrets, artillery): a number or { "min", "max" }, from 0 to most, min at most max; null when left out.
    private static IntRange? Fixtures(string field, JToken? token, int most, List<string> problems)
    {
        IntRange? fixtures = token switch
        {
            null => null,
            { Type: JTokenType.Integer } n => new IntRange((int)n, (int)n),
            JObject { } range when range["min"] is { Type: JTokenType.Integer } min && range["max"] is { Type: JTokenType.Integer } max && range.Count == 2 =>
                new IntRange((int)min, (int)max),
            _ => new IntRange(-1, -1)
        };
        if (fixtures is { } f && (f.Min < 0 || f.Max > most || f.Min > f.Max))
        {
            problems.Add($"{field} must be a number or {{ \"min\", \"max\" }} from 0 to {most}, min at most max, not '{token!.ToString(Formatting.None)}'");
            return null;
        }

        return fixtures;
    }

    private static IntRange Range(RangeDto? range) => range == null ? new IntRange(0, -1) : new IntRange(range.Min, range.Max);

    // The files' JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public BoardDto? Board { get; set; }
        public PayDto? Pay { get; set; }
        public EnemiesDto? Enemies { get; set; }
    }

    private sealed class BoardDto
    {
        public List<RingDto>? Rings { get; set; }
        public int RenewDays { get; set; }
        public WeightsDto? Weights { get; set; }
        public FrontlineDto? Frontline { get; set; }
    }

    private sealed class FrontlineDto
    {
        public int Offers { get; set; }
        public int Days { get; set; }
    }

    private sealed class WeightsDto
    {
        public int Holder { get; set; }
        public int Attacker { get; set; }
        public int Target { get; set; }
    }

    private sealed class RingDto
    {
        public int? Days { get; set; }
        public int Offers { get; set; }
    }

    private sealed class TemplatesDto
    {
        public int SchemaVersion { get; set; }
        public JArray? Templates { get; set; }
    }

    // Takes whole numbers only, where reading from a token rounds.
    private sealed class WholeNumberConverter : JsonConverter
    {
        public override bool CanWrite => false;

        public override bool CanConvert(Type objectType) => objectType == typeof(int) || objectType == typeof(int?);

        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) => reader.TokenType switch
        {
            JsonToken.Null when objectType == typeof(int?) => null,
            JsonToken.Integer when reader.Value is long and >= int.MinValue and <= int.MaxValue => Convert.ToInt32(reader.Value),
            _ => throw new JsonSerializationException($"'{reader.Path}' must be a whole number, line {LineOf((IJsonLineInfo)reader)}")
        };

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => throw new NotSupportedException();
    }

    private sealed class PayDto
    {
        public int PerDifficulty { get; set; }
        public int BonusPerObjective { get; set; }
        public int RoundTo { get; set; } = 1;
        public double ShareFactor { get; set; } = 1;
        public double RestFactor { get; set; }
        public double ContestedFactor { get; set; } = 1;
        public double FrontlineFactor { get; set; } = 1;
        public RangeDto? SalvageSharePercent { get; set; }
    }

    private sealed class EnemiesDto
    {
        public double SpawnModifierPerDifficulty { get; set; }
        public double PointLimitModifierPerDifficulty { get; set; }
    }

    internal sealed class RangeDto
    {
        public int Min { get; set; }
        public int Max { get; set; }
    }

    private sealed class TemplateDto
    {
        [JsonProperty(Required = Newtonsoft.Json.Required.DisallowNull)]
        public string Id { get; set; } = "";

        [JsonProperty(Required = Newtonsoft.Json.Required.DisallowNull)]
        public string Name { get; set; } = "";

        [JsonProperty(Required = Newtonsoft.Json.Required.DisallowNull)]
        public string Mission { get; set; } = "";

        [JsonProperty(Required = Newtonsoft.Json.Required.DisallowNull)]
        public string Map { get; set; } = "";

        [JsonProperty(Required = Newtonsoft.Json.Required.DisallowNull)]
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
        public string? Type { get; set; }
        public string? Recipe { get; set; }
        public Dictionary<string, JToken>? Vars { get; set; }
        public List<BriefingLineDto>? Briefing { get; set; }
        public string? AsMade { get; set; }
        public SiteDto? Site { get; set; }
        public List<PointDto?>? Points { get; set; }
        public string? Layout { get; set; }
        public AlliesDto? Allies { get; set; }
    }

    private sealed class AlliesDto
    {
        public double Share { get; set; }
        public List<int>? Count { get; set; }
        public List<string>? Way { get; set; }
    }

    internal sealed class SiteDto
    {
        public double X { get; set; }
        public double Y { get; set; }
    }

    private sealed class PointDto
    {
        public string? Name { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
    }

    internal sealed class RevealDto
    {
        public int FromDifficulty { get; set; } = 1;
        public double Within { get; set; } = MarkReveal.DefaultWithin;
    }

    internal sealed class ObjectiveDto
    {
        [JsonProperty(Required = Newtonsoft.Json.Required.DisallowNull)]
        public string Id { get; set; } = "";

        [JsonProperty(Required = Newtonsoft.Json.Required.DisallowNull)]
        public string Label { get; set; } = "";

        public bool Required { get; set; }
        public string? Kind { get; set; }
        public int? Seconds { get; set; }
        public string? Place { get; set; }
        public double? Radius { get; set; }
        public string? Tag { get; set; }
        public string? DeliverTo { get; set; }
        public string? DeliverLabel { get; set; }
        public int Stage { get; set; } = 1;
        public string? Notice { get; set; }
        public string? EscortTo { get; set; }
        public int? Within { get; set; }
        public int? Need { get; set; }
        public RevealDto? Reveal { get; set; }
        public bool? Clear { get; set; }
        public string? Prompt { get; set; }
        public bool? Find { get; set; }
        public int? Sites { get; set; }
        public string? Structures { get; set; }
        public string? Unit { get; set; }
        public List<SiteDto?>? Guns { get; set; }
        public double? Health { get; set; }
        public JToken? Lose { get; set; }
        public JToken? Until { get; set; }
        public JToken? Turrets { get; set; }
        public JToken? Artillery { get; set; }
        public string? Variant { get; set; }
        public int? Count { get; set; }
        public string? To { get; set; }
        public string? Of { get; set; }
        public string? Stranded { get; set; }
        public double? Hull { get; set; }
        public bool? Column { get; set; }
        public List<EscortChoiceDto?>? ByDifficulty { get; set; }
    }

    internal sealed class EscortChoiceDto
    {
        public BoundsDto? Difficulty { get; set; }
        public string? Variant { get; set; }
        public bool? Weapons { get; set; }
    }

    internal sealed class BoundsDto
    {
        public int Min { get; set; } = 1;
        public int Max { get; set; } = 10;
    }
}
