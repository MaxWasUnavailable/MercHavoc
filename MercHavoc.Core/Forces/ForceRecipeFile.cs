using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Forces;

/// <summary>
///     A parsed force recipe file: JSON with a <c>schemaVersion</c>, the threat <c>budget</c>, the <c>difficulty</c>
///     bands (tier ceiling and mix), the <c>guardrails</c>, faction-neutral <c>squadPatterns</c>, the <c>hostility</c>
///     spawns and the <c>recipes</c>.
///     A recipe spawn uses the force spawn grammar of <see cref="ForceFile" /> with a <c>pattern</c> (one or a list to
///     pick from) or a faction <c>squadTag</c> and a budget <c>share</c> instead of a squad and a count; recipes are
///     faction- and map-neutral, so they name no objective of their own. A hostility spawn is a recipe reinforcement with
///     the hostility <c>levels</c> it is sent at; it is finite, no target, has no tag and is in no column. Comments are allowed and unknown
///     fields are errors. Templates' <c>recipe</c> names and factions' recipe factors are checked against the contract
///     content, a template whose type no recipe is a default of needs a recipe or hand-written forces, and the recipe of a
///     template with an objective that counts units (those of its type, when it has no forces either) fields as many as it needs.
/// </summary>
public sealed class ForceRecipeFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    // The highest budget share of a reinforcement, whose threat comes on top of the start's.
    private const int MaxReinforcementShare = 2;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private ForceRecipeFile(ForceRecipes? content, IReadOnlyList<string> fileErrors, IReadOnlyList<TemplateProblem> templateProblems)
    {
        Content = content;
        FileErrors = fileErrors;
        TemplateProblems = templateProblems;
    }

    /// <summary>The content, or null if the file has problems of its own.</summary>
    public ForceRecipes? Content { get; }

    /// <summary>Problems of the file itself.</summary>
    public IReadOnlyList<string> FileErrors { get; }

    /// <summary>Problems of templates with their recipes, which leave out those templates.</summary>
    public IReadOnlyList<TemplateProblem> TemplateProblems { get; }

    /// <summary>All problems found.</summary>
    public IReadOnlyList<string> Errors => [..FileErrors, ..TemplateProblems.Select(p => p.ToString())];

    /// <summary>Parses a force recipe file against <paramref name="contracts" />. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static ForceRecipeFile Parse(string json, ContractContent contracts)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid force recipe file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid force recipe file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported force recipe file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Budget == null || file.Guardrails == null)
            return Failed("budget and guardrails are required");

        var errors = new List<string>();
        var budget = new ForceBudget(file.Budget.Base, file.Budget.PerDifficulty);
        if (budget.Base < 1 || budget.PerDifficulty < 0)
            errors.Add("budget: base must be at least 1 and perDifficulty can't be negative");
        var bands = Bands(file.Difficulty ?? [], errors);
        var guardrails = Guardrails(file.Guardrails, errors);
        foreach (var band in bands.Where(b => b.MaxStartUnits is { } units && (units < guardrails.MinStartUnits || units > guardrails.MaxStartUnits)))
            errors.Add($"difficulty band up to {band.Max}: maxStartUnits must be from the guardrails' minStartUnits to their maxStartUnits");

        var patterns = (file.SquadPatterns ?? []).Select(p => ToPattern(p, errors)).ToList();
        CheckIds("squad pattern", patterns.Select(p => p.Id), errors);
        var hostility = (file.Hostility ?? []).Select((h, i) => ToHostility(h, $"hostility {i + 1}", patterns, errors)).ToList();
        var recipes = (file.Recipes ?? []).Select(r => ToRecipe(r, patterns, guardrails, errors)).ToList();
        CheckIds("recipe", recipes.Select(r => r.Id), errors);
        if (recipes.Any(r => r.Id == ContractTemplate.NoRecipe))
            errors.Add($"recipe id '{ContractTemplate.NoRecipe}' is reserved for keeping the map's own spawning");

        foreach (var faction in contracts.Factions)
            errors.AddRange(faction.RecipeFactors.Keys.Where(id => recipes.All(r => r.Id != id)).Select(id => $"faction '{faction.Id}': recipes: unknown recipe '{id}'"));
        var problems = new List<TemplateProblem>();
        foreach (var template in contracts.Templates.Where(t => t.Recipe != null && t.Recipe != ContractTemplate.NoRecipe && recipes.All(r => r.Id != t.Recipe)))
            problems.Add(new TemplateProblem(template, $"unknown recipe '{template.Recipe}'"));
        foreach (var template in contracts.Templates.Where(t => t.Recipe == null && t.Forces.Count == 0 && recipes.All(r => !r.MissionTypes.Contains(t.Type))))
            problems.Add(new TemplateProblem(template, $"no recipe is a default of type '{template.Type}'; it needs forces, a recipe or \"recipe\": \"none\""));
        foreach (var template in contracts.Templates.Where(t => t.Type == ContractTemplate.DuelType && t.Recipe == null && t.Forces.Count == 0))
            problems.Add(new TemplateProblem(template, "a duel needs a recipe of its size or forces"));
        foreach (var template in contracts.Templates)
            if (recipes.FirstOrDefault(r => r.Id == template.Recipe)?.StartUnits is { } size && template.MaxSquadmates != size - 1)
                problems.Add(new TemplateProblem(template, $"recipe '{template.Recipe}' fields {size} units, so maxSquadmates must be {size - 1}"));

        var content = new ForceRecipes(budget, bands, guardrails, patterns, hostility, recipes);
        problems.AddRange(contracts.Templates.SelectMany(t => CheckUnits(t, content).Select(e => new TemplateProblem(t, e))));
        problems.AddRange(from template in contracts.Templates
            from recipe in content.For(template)
            from lacks in recipe.Placements.Select(template.Lacks)
            where lacks != null
            select new TemplateProblem(template, $"recipe '{recipe.Id}' spawns at {lacks}, which it doesn't have"));
        problems.AddRange(contracts.Templates.Where(t => t.Forces.Count == 0)
            .SelectMany(t => UnusedPoints(t, content).Select(p => new TemplateProblem(t, $"point '{p.Name}' is used by nothing"))));

        return new ForceRecipeFile(errors.Count > 0 ? null : content, errors, problems);
    }

    // The points neither an objective nor a recipe of the template places anything at and its allies don't take.
    private static IEnumerable<ContractPoint> UnusedPoints(ContractTemplate template, ForceRecipes recipes)
    {
        var places = template.Objectives.SelectMany(o => new[] { o.Spec?.Place, o.Spec?.DeliverTo })
            .Concat(recipes.For(template).SelectMany(r => r.Placements)).OfType<ForcePlacement>().ToList();
        return places.Any(p => p.Kind == ForcePlacementKind.Points)
            ? []
            : template.Points.Where(point => template.Allies?.Way.Contains(point.Name) != true && !places.Any(p => p.Kind == ForcePlacementKind.Point && p.Target == point.Name));
    }

    // Every force of a recipe the template can field has as many units its objectives count as they need, at every difficulty
    // of the template, which for a required one don't all come after it. A template with forces and no recipe of its own lists
    // one for each target (ForceFile).
    private static IEnumerable<string> CheckUnits(ContractTemplate template, ForceRecipes recipes)
    {
        if (template.Recipe == null && template.Forces.Count > 0)
            return [];
        return from objective in template.Objectives.Where(o => o.Spec is { CountsUnits: true })
            from recipe in recipes.For(template)
            let problem = Enumerable.Range(template.Difficulty.Min, Math.Max(0, template.Difficulty.Max - template.Difficulty.Min + 1))
                .Select(d => UnitProblem(objective, recipe, d, template, recipes)).FirstOrDefault(p => p != null)
            where problem != null
            select $"{template.KindName(objective.Id)} objective '{objective.Id}': recipe '{recipe.Id}' {problem}";
    }

    private static string? UnitProblem(ObjectiveOption objective, ForceRecipe recipe, int difficulty, ContractTemplate template, ForceRecipes recipes)
    {
        var spec = objective.Spec!;
        var start = recipe.Start.Sum(s => recipes.Counted(s, spec.Tag, difficulty));
        var waves = recipe.Reinforcements.Where(r => !spec.NeedsNumber || r.When.IsCertain(objective.Stage))
            .Select(r => (r.When, Units: recipes.Counted(r.Spawn, spec.Tag, difficulty))).Where(w => w.Units > 0).ToList();
        var fielded = start + waves.Sum(w => w.Units);
        if (ForceFile.MayNeverCome(recipe.Reinforcements.Where(r => recipes.CanCount(r.Spawn, spec.Tag)).Select(r => r.When), objective) is { } wave)
            return wave;
        if (fielded == 0)
            return $"has no {ForceFile.Counted(spec.Tag)} that every force fields at difficulty {difficulty}";
        if (fielded < spec.NeedsUnits)
            return ForceFile.TooFew(fielded, spec, difficulty);
        return start == 0 && ForceFile.ComeAfter(waves.Select(w => w.When), objective, template) ? "fields what it counts only after the objective" : null;
    }

    private static List<DifficultyBand> Bands(List<BandDto> dtos, List<string> errors)
    {
        var bands = new List<DifficultyBand>();
        var previous = 0;
        foreach (var dto in dtos)
        {
            var where = $"difficulty band up to {dto.Max}";
            if (dto.Max <= previous || dto.Max > 10)
                errors.Add($"{where}: max must rise from band to band, up to 10");
            if (dto.Ceiling is < 1 or > CatalogueUnit.MaxTier)
                errors.Add($"{where}: ceiling must be from 1 to {CatalogueUnit.MaxTier}");
            var mix = new Dictionary<int, int>();
            foreach (var pair in dto.Mix ?? new Dictionary<string, int>())
                if (int.TryParse(pair.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var tier) && tier is >= 1 and <= CatalogueUnit.MaxTier && pair.Value >= 0)
                    mix[tier] = pair.Value;
                else
                    errors.Add($"{where}: mix '{pair.Key}': {pair.Value} must be a tier from 1 to {CatalogueUnit.MaxTier} with a weight of at least 0");
            if (!mix.Any(m => m.Key <= dto.Ceiling && m.Value > 0))
                errors.Add($"{where}: mix needs a weight on a tier up to the ceiling");
            if (dto.VariantCeiling is { } variantCeiling && (variantCeiling < 1 || variantCeiling > dto.Ceiling))
                errors.Add($"{where}: variantCeiling must be from 1 to its ceiling");
            bands.Add(new DifficultyBand(dto.Max, dto.Ceiling, mix, dto.MaxStartUnits, dto.VariantCeiling));
            previous = Math.Max(previous, dto.Max);
        }

        if (bands.Count == 0 || bands[bands.Count - 1].Max != 10)
            errors.Add("difficulty needs bands up to difficulty 10");
        return bands;
    }

    private static ForceGuardrails Guardrails(GuardrailsDto dto, List<string> errors)
    {
        var guardrails = new ForceGuardrails(dto.MaxLiving, dto.MaxStartUnits, dto.MaxFiringUnits, dto.MinStartUnits, dto.MaxStartSquads, dto.MaxPodCopies);
        if (new[] { dto.MaxLiving, dto.MaxStartUnits, dto.MaxFiringUnits, dto.MaxStartSquads, dto.MaxPodCopies }.Any(n => n < 1) || dto.MinStartUnits < 0)
            errors.Add("guardrails: the maximums must be at least 1 and minStartUnits can't be negative");
        if (dto.MaxStartUnits > dto.MaxLiving || dto.MaxFiringUnits > dto.MaxLiving || dto.MinStartUnits > dto.MaxStartUnits)
            errors.Add("guardrails: maxStartUnits and maxFiringUnits can't exceed maxLiving, nor minStartUnits maxStartUnits");
        return guardrails;
    }

    private static SquadPattern ToPattern(PatternDto dto, List<string> errors)
    {
        var problems = new List<string>();
        var slots = (dto.Slots ?? []).Select((s, i) => ToSlot(s, $"slot {i + 1}", problems)).ToList();
        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i].Same && i == 0)
                problems.Add("slot 1: same needs a slot before it");
            if (!slots[i].Same && slots.Skip(i + 1).FirstOrDefault() is { Same: true } && (slots[i].Optional || slots[i].MinDifficulty > Math.Max(1, dto.MinDifficulty)))
                problems.Add($"slot {i + 1}: a slot others are the same as isn't optional and is there from the pattern's lowest difficulty");
        }

        if (!slots.Any(s => !s.Optional && s.MinDifficulty <= Math.Max(1, dto.MinDifficulty)))
            problems.Add("needs a slot that isn't optional, at its lowest difficulty too");
        if (dto.MinDifficulty is < 1 or > 10)
            problems.Add("minDifficulty must be from 1 to 10");
        errors.AddRange(problems.Select(p => $"squad pattern '{dto.Id}': {p}"));
        return new SquadPattern(dto.Id, slots, dto.MinDifficulty);
    }

    private static SquadSlot ToSlot(SlotDto dto, string entry, List<string> problems)
    {
        var roles = dto.Same ? [] : Names(dto.Role);
        if (dto.Same && (dto.Role != null || dto.Tier != null))
            problems.Add($"{entry}: a slot with same takes no role or tier");
        else if (!dto.Same && (roles == null || roles.Count == 0))
            problems.Add($"{entry}: role must be a role or a list of roles");
        if (dto.Tag == "")
            problems.Add($"{entry}: tag can't be empty");
        foreach (var role in (roles ?? []).Where(r => !UnitRoles.All.Contains(r)))
            problems.Add($"{entry}: unknown role '{role}'; expected {string.Join(", ", UnitRoles.All)}");

        var tier = dto.Tier switch
        {
            null => SlotTier.Drawn,
            { Type: JTokenType.Integer } t when t.Value<int>() is >= 1 and <= CatalogueUnit.MaxTier => new SlotTier(SlotTierKind.Exact, t.Value<int>()),
            { Type: JTokenType.String } t when t.Value<string>() == "low" => new SlotTier(SlotTierKind.Low),
            { Type: JTokenType.String } t when t.Value<string>() == "ceiling" => new SlotTier(SlotTierKind.Ceiling),
            _ => null
        };
        if (tier == null)
            problems.Add($"{entry}: tier must be from 1 to {CatalogueUnit.MaxTier}, \"low\" or \"ceiling\"");
        if (dto.MinDifficulty is < 1 or > 10)
            problems.Add($"{entry}: minDifficulty must be from 1 to 10");
        return new SquadSlot(roles ?? [], tier ?? SlotTier.Drawn, dto.Optional, dto.MinDifficulty, dto.Tag, dto.Same);
    }

    private static ForceRecipe ToRecipe(RecipeDto dto, IReadOnlyList<SquadPattern> patterns, ForceGuardrails guardrails, List<string> errors)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(dto.Label))
            problems.Add("needs a label");
        var types = dto.MissionTypes ?? [];
        problems.AddRange(types.Where(t => !ContractTemplate.MissionTypes.Contains(t))
            .Select(t => $"unknown mission type '{t}'; expected {string.Join(", ", ContractTemplate.MissionTypes)}"));
        if (dto.Weight < 1)
            problems.Add("weight must be at least 1");
        if (dto.PayMultiplier <= 0)
            problems.Add("payMultiplier must be positive");
        if (dto.BudgetFactor <= 0)
            problems.Add("budgetFactor must be positive");

        var start = (dto.Start ?? []).Select((s, i) => ToSpawn(s, $"start {i + 1}", true, patterns, problems)).ToList();
        var reinforcements = (dto.Reinforcements ?? []).Select((r, i) => ToReinforcement(r, $"reinforcement {i + 1}", patterns, problems)).ToList();
        var spawns = start.Select((s, i) => (Entry: $"start {i + 1}", Spawn: s))
            .Concat(reinforcements.Select((r, i) => (Entry: $"reinforcement {i + 1}", r.Spawn))).ToList();
        problems.AddRange(spawns.Where(e => e.Spawn.Order == ForceOrder.Escort && !spawns.Any(c =>
                c.Spawn.Order == ForceOrder.Convoy && c.Spawn.Column == e.Spawn.Column && c.Spawn.Required(e.Spawn.MinDifficulty)))
            .Select(e => $"{e.Entry}: an escort spawn needs a convoy spawn of its column in every force that fields it"));
        if (!dto.Ambient && start.Count == 0)
            problems.Add("needs a start spawn unless it is ambient");
        if (start.Count + reinforcements.Count == 0)
            problems.Add("needs a start spawn or a reinforcement");
        if (start.Sum(s => s.Share) > 1 + 1e-9)
            problems.Add("the start spawns' shares add up to more than 1");
        if (dto.StartUnits is { } units)
        {
            if (units < 1 || units > guardrails.MaxStartUnits)
                problems.Add($"startUnits must be from 1 to the guardrails' maxStartUnits, {guardrails.MaxStartUnits}");
            if (dto.Ambient)
                problems.Add("startUnits needs a recipe that isn't ambient");
            if (reinforcements.Count > 0)
                problems.Add("a recipe with startUnits fields only its start, so it has no reinforcements");
        }

        errors.AddRange(problems.Select(p => $"recipe '{dto.Id}': {p}"));
        return new ForceRecipe(dto.Id, dto.Label, types, dto.Weight, dto.PayMultiplier, dto.Ambient, start, reinforcements, dto.StartUnits) { BudgetFactor = dto.BudgetFactor };
    }

    private static RecipeSpawn ToSpawn(SpawnDto dto, string entry, bool start, IReadOnlyList<SquadPattern> patterns, List<string> problems)
    {
        var names = dto.Pattern == null ? [] : Names(dto.Pattern);
        if (names == null)
            problems.Add($"{entry}: pattern must be a pattern id or a list of them");
        names ??= [];
        if ((names.Count > 0) == (dto.SquadTag != null))
            problems.Add($"{entry}: needs either a pattern or a squadTag");
        if (dto.SquadTag == "")
            problems.Add($"{entry}: squadTag can't be empty");
        problems.AddRange(names.Where(n => patterns.All(p => p.Id != n)).Select(n => $"{entry}: unknown squad pattern '{n}'"));
        var maxShare = start ? 1 : MaxReinforcementShare;
        if (!(dto.Share > 0 && dto.Share <= maxShare))
            problems.Add($"{entry}: share must be above 0 and at most {maxShare}");
        if (dto.MinDifficulty is < 1 or > 10)
            problems.Add($"{entry}: minDifficulty must be from 1 to 10");
        if (dto.Chance is not (> 0 and <= 1))
            problems.Add($"{entry}: chance must be above 0 and at most 1");
        if (dto.MaxCopies is < 1)
            problems.Add($"{entry}: maxCopies must be at least 1");

        var at = ForceFile.Placement(dto.At, entry, problems);
        if (at.Kind == ForcePlacementKind.NearObjective)
            problems.Add($"{entry}: a recipe can't spawn near a named objective");
        if (at.Kind == ForcePlacementKind.Point)
            problems.Add($"{entry}: a recipe can't spawn at a named point");
        var order = ForceFile.Order(dto.Order, entry, problems);
        ForceFile.CheckColumn(order, dto, entry, problems);
        var onContact = ForceFile.OnContact(order, dto, entry, problems);
        var entryKind = ForceFile.Entry(dto.Entry, entry, problems);
        ForceFile.CheckAroundSites(at, order, entryKind, entry, problems);
        if (order == ForceOrder.Shell && patterns.Where(p => names.Contains(p.Id)).Any(p => p.Slots.All(s => s.Optional || s.Tag != ForceSpawn.GunTag)))
            problems.Add($"{entry}: every pattern of a spawn that is to shell needs a slot with tag '{ForceSpawn.GunTag}' that isn't optional");
        ForceRespawn? respawn = null;
        if (dto.Respawn != null)
        {
            if (dto.Respawn.DelaySeconds < 0)
                problems.Add($"{entry}: respawn.delaySeconds can't be negative");
            respawn = new ForceRespawn(ForceFile.Times(dto.Respawn.Times, $"{entry}: respawn", problems), dto.Respawn.DelaySeconds);
        }

        if (dto.Target == true && respawn != null)
            problems.Add($"{entry}: a spawn that respawns can't be a target");
        if (dto.Tag == "")
            problems.Add($"{entry}: tag can't be empty");
        else if (respawn != null && (dto.Tag != null || HasTags(names, patterns)))
            problems.Add($"{entry}: a spawn that respawns can't have a tag");
        return new RecipeSpawn(names, dto.SquadTag, dto.Share, at, order, entryKind, respawn, dto.Target ?? (start && respawn == null),
            dto.MinDifficulty, dto.Chance, dto.Optional, dto.MaxCopies, dto.Tag, dto.Speed ?? 1, onContact, dto.Column);
    }

    // True when a slot of one of the patterns has a tag.
    private static bool HasTags(IReadOnlyList<string> names, IReadOnlyList<SquadPattern> patterns) =>
        patterns.Where(p => names.Contains(p.Id)).Any(p => p.Slots.Any(s => s.Tag != null));

    private static RecipeReinforcement ToReinforcement(ReinforcementDto dto, string entry, IReadOnlyList<SquadPattern> patterns, List<string> problems)
    {
        var spawn = ToSpawn(dto, entry, false, patterns, problems);
        var when = ForceFile.Trigger(dto.When, entry, problems);
        if (when.ObjectiveId != null)
            problems.Add($"{entry}: a recipe names objectives only as \"{ForceTrigger.Required}\" or \"{ForceTrigger.Any}\"");
        var times = Times(dto.Times, entry, problems);
        if (times is not { Max: 1 } && !when.Repeats)
            problems.Add($"{entry}: when {ForceFile.Key(when.Kind)} can happen only once, so times must be 1");
        if (dto.DelaySeconds < 0)
            problems.Add($"{entry}: delaySeconds can't be negative");
        problems.AddRange(BriefingText.Problems(dto.Notice ?? "", BriefingText.Always).Select(e => $"{entry}: notice: {e}"));
        return new RecipeReinforcement(spawn, when, times, dto.DelaySeconds, string.IsNullOrWhiteSpace(dto.Notice) ? null : dto.Notice);
    }

    // A reinforcement that comes on top of any contract's force: it is finite, no target, has no tag and is in no column.
    internal static RecipeReinforcement ToExtra(ReinforcementDto dto, string entry, IReadOnlyList<SquadPattern> patterns, List<string> problems)
    {
        var reinforcement = ToReinforcement(dto, entry, patterns, problems);
        if (reinforcement.Times == null || reinforcement.Spawn.Respawn is { Times: null })
            problems.Add($"{entry}: times and respawn can't be \"{ForceFile.Forever}\"");
        if (reinforcement.Spawn.Target)
            problems.Add($"{entry}: can't be a target");
        if (reinforcement.Spawn.Tag != null || HasTags(reinforcement.Spawn.Patterns, patterns))
            problems.Add($"{entry}: can't have a tag");
        if (reinforcement.Spawn.Order is ForceOrder.Convoy or ForceOrder.Escort)
            problems.Add($"{entry}: can't be a convoy or an escort");
        return reinforcement;
    }

    private static HostilitySpawn ToHostility(HostilityDto dto, string entry, IReadOnlyList<SquadPattern> patterns, List<string> problems)
    {
        var names = dto.Levels ?? [];
        var known = string.Join(" or ", ReputationFile.HostilityNames.Keys);
        if (names.Count == 0)
            problems.Add($"{entry}: levels needs {known}");
        problems.AddRange(names.Where(n => !ReputationFile.HostilityNames.ContainsKey(n)).Select(n => $"{entry}: unknown level '{n}'; expected {known}"));

        var reinforcement = ToExtra(dto, entry, patterns, problems);
        if (reinforcement.Spawn.At.Kind is ForcePlacementKind.Site or ForcePlacementKind.Points)
            problems.Add($"{entry}: can't spawn at the site or the points, which most contracts don't have");
        if (reinforcement.Spawn.At.Kind == ForcePlacementKind.AroundSites)
            problems.Add($"{entry}: can't spawn round the sites, which most contracts don't have");
        return new HostilitySpawn(names.Where(ReputationFile.HostilityNames.ContainsKey).Select(n => ReputationFile.HostilityNames[n]).ToList(), reinforcement);
    }

    // A number, a { min, max } range scaled by difficulty, or "forever" (null); 1 when absent.
    private static IntRange? Times(JToken? token, string entry, List<string> problems)
    {
        if (token is { Type: JTokenType.Object })
        {
            var min = token["min"];
            var max = token["max"];
            if (token.Children().Count() == 2 && min is { Type: JTokenType.Integer } && max is { Type: JTokenType.Integer } &&
                min.Value<int>() >= 1 && max.Value<int>() >= min.Value<int>())
                return new IntRange(min.Value<int>(), max.Value<int>());
            problems.Add($"{entry}: times must be at least 1, a range {{ min, max }} from at least 1, or \"{ForceFile.Forever}\"");
            return new IntRange(1, 1);
        }

        return ForceFile.Times(token, entry, problems) is { } times ? new IntRange(times, times) : null;
    }

    // A name or a list of names; null for anything else.
    private static List<string>? Names(JToken? token) => token switch
    {
        { Type: JTokenType.String } => [token.Value<string>()!],
        { Type: JTokenType.Array } when token.All(t => t.Type == JTokenType.String) => token.Values<string>().Select(s => s!).ToList(),
        _ => null
    };

    private static void CheckIds(string kind, IEnumerable<string> ids, List<string> errors)
    {
        var seen = new HashSet<string>();
        foreach (var id in ids)
        {
            if (!ContentId.IsValid(id))
                errors.Add($"{kind} '{id}': {ContentId.Rule}");
            else if (!seen.Add(id))
                errors.Add($"{kind} id '{id}' is used twice");
        }
    }

    private static ForceRecipeFile Failed(string error) => new(null, [error], []);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public BudgetDto? Budget { get; set; }
        public List<BandDto>? Difficulty { get; set; }
        public GuardrailsDto? Guardrails { get; set; }
        public List<PatternDto>? SquadPatterns { get; set; }
        public List<HostilityDto>? Hostility { get; set; }
        public List<RecipeDto>? Recipes { get; set; }
    }

    private sealed class BudgetDto
    {
        public int Base { get; set; }
        public int PerDifficulty { get; set; }
    }

    private sealed class BandDto
    {
        public int Max { get; set; }
        public int Ceiling { get; set; }
        public Dictionary<string, int>? Mix { get; set; }
        public int? MaxStartUnits { get; set; }
        public int? VariantCeiling { get; set; }
    }

    private sealed class GuardrailsDto
    {
        public int MaxLiving { get; set; }
        public int MaxStartUnits { get; set; }
        public int MaxFiringUnits { get; set; }
        public int MinStartUnits { get; set; }
        public int MaxStartSquads { get; set; }
        public int MaxPodCopies { get; set; }
    }

    private sealed class PatternDto
    {
        public string Id { get; set; } = "";
        public List<SlotDto>? Slots { get; set; }
        public int MinDifficulty { get; set; } = 1;
    }

    private sealed class SlotDto
    {
        public JToken? Role { get; set; }
        public JToken? Tier { get; set; }
        public bool Optional { get; set; }
        public int MinDifficulty { get; set; } = 1;
        public string? Tag { get; set; }
        public bool Same { get; set; }
    }

    private sealed class RecipeDto
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public List<string>? MissionTypes { get; set; }
        public int Weight { get; set; } = 1;
        public double PayMultiplier { get; set; } = 1;
        public double BudgetFactor { get; set; } = 1;
        public bool Ambient { get; set; }
        public int? StartUnits { get; set; }
        public List<SpawnDto>? Start { get; set; }
        public List<ReinforcementDto>? Reinforcements { get; set; }
    }

    internal class SpawnDto : ForceFile.ColumnDto
    {
        public JToken? Pattern { get; set; }
        public string? SquadTag { get; set; }
        public double Share { get; set; }
        public string? Order { get; set; }
        public string? Entry { get; set; }
        public ForceFile.RespawnDto? Respawn { get; set; }
        public bool? Target { get; set; }
        public int MinDifficulty { get; set; } = 1;
        public double Chance { get; set; } = 1;
        public bool Optional { get; set; }
        public int? MaxCopies { get; set; }
        public string? Tag { get; set; }
    }

    internal class ReinforcementDto : SpawnDto
    {
        public ForceFile.WhenDto? When { get; set; }
        public JToken? Times { get; set; }
        public double DelaySeconds { get; set; }
        public string? Notice { get; set; }
    }

    private sealed class HostilityDto : ReinforcementDto
    {
        public List<string>? Levels { get; set; }
    }
}
