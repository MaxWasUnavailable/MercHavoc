using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A parsed force content file: JSON with a <c>schemaVersion</c>, <c>squads</c> (unit groups and variants of a faction) and
///     <c>forces</c> (start spawns and reinforcements of squads). Comments are allowed and unknown fields are errors.
///     References are checked against each other and against the contract content: squad factions, and the forces, their
///     factions and the objectives they name for every template that lists them. Variant ids are checked against the
///     variants given, unit group names by the game mode in a mission.
/// </summary>
public sealed class ForceFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The <c>times</c> value of a reinforcement or respawn without end.</summary>
    public const string Forever = "forever";

    /// <summary>The largest speed factor of a convoy or escort spawn, its factor on contact included.</summary>
    public const double MaxSpeed = 2;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };
    private static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

    private ForceFile(ForceContent? content, IReadOnlyList<string> fileErrors, IReadOnlyList<TemplateProblem> templateProblems)
    {
        Content = content;
        FileErrors = fileErrors;
        TemplateProblems = templateProblems;
    }

    /// <summary>The content, or null if the file has problems of its own.</summary>
    public ForceContent? Content { get; }

    /// <summary>Problems of the file itself.</summary>
    public IReadOnlyList<string> FileErrors { get; }

    /// <summary>Problems of templates with the forces they list, which leave out those templates.</summary>
    public IReadOnlyList<TemplateProblem> TemplateProblems { get; }

    /// <summary>All problems found.</summary>
    public IReadOnlyList<string> Errors => [..FileErrors, ..TemplateProblems.Select(p => p.ToString())];

    /// <summary>
    ///     Parses a force content file against <paramref name="contracts" />; a variant a squad fields must be one of
    ///     <paramref name="variants" /> (ids match case-insensitively), or any variant without them. Problems are reported in
    ///     <see cref="Errors" />, never thrown.
    /// </summary>
    public static ForceFile Parse(string json, ContractContent contracts, IReadOnlyCollection<string>? variants = null)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid force file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid force file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported force file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var squads = (file.Squads ?? []).Select(l => new ForceSquad(l.Id, l.Faction, (l.Groups ?? []).Select(g => g ?? "").ToList())).ToList();
        CheckIds("squad", squads.Select(l => l.Id), errors);
        foreach (var squad in squads)
        {
            if (contracts.Faction(squad.Faction) == null)
                errors.Add($"squad '{squad.Id}': unknown faction '{squad.Faction}'");
            if (squad.Groups.Count == 0 || squad.Groups.Any(string.IsNullOrWhiteSpace))
                errors.Add($"squad '{squad.Id}': needs unit group names");
        }

        var forces = (file.Forces ?? []).Select(f => ToForce(f, squads, errors)).ToList();
        CheckIds("force", forces.Select(f => f.Id), errors);
        if (variants != null)
            errors.AddRange(UnknownVariants(squads, forces, variants));
        var problems = contracts.Templates.SelectMany(t => Check(t, forces, squads).Select(e => new TemplateProblem(t, e))).ToList();

        return new ForceFile(errors.Count > 0 ? null : new ForceContent(squads, forces), errors, problems);
    }

    private static IEnumerable<string> UnknownVariants(IReadOnlyList<ForceSquad> squads, IReadOnlyList<ForceDefinition> forces,
        IReadOnlyCollection<string> variants)
    {
        var known = new HashSet<string>(variants, StringComparer.OrdinalIgnoreCase);
        foreach (var squad in squads)
        foreach (var variant in squad.Variants.Where(id => !known.Contains(id)))
        {
            var users = forces.Where(f => f.Spawns.Any(s => s.Squad == squad.Id)).Select(f => $"'{f.Id}'").ToList();
            yield return $"squad '{squad.Id}'{(users.Count == 0 ? "" : $" of force {string.Join(", ", users)}")}: unknown variant '{variant}'";
        }
    }

    private static ForceDefinition ToForce(ForceDto dto, IReadOnlyList<ForceSquad> squads, List<string> errors)
    {
        var problems = new List<string>();
        var start = (dto.Start ?? []).Select((s, i) => ToSpawn(s, $"start {i + 1}", true, problems)).ToList();
        var reinforcements = (dto.Reinforcements ?? []).Select((r, i) => ToReinforcement(r, $"reinforcement {i + 1}", problems)).ToList();
        var entries = start.Select((s, i) => (Entry: $"start {i + 1}", Spawn: s))
            .Concat(reinforcements.Select((r, i) => (Entry: $"reinforcement {i + 1}", r.Spawn))).ToList();
        var spawns = entries.Select(e => e.Spawn).ToList();
        if (spawns.Count == 0)
            problems.Add("needs a start spawn or a reinforcement");
        problems.AddRange(entries.Where(e => e.Spawn.Order == ForceOrder.Escort && !spawns.Any(s => s.Order == ForceOrder.Convoy && s.Column == e.Spawn.Column))
            .Select(e => $"{e.Entry}: an escort spawn needs a convoy spawn of its column in its force"));

        problems.AddRange(spawns.Select(s => s.Squad).Distinct().Where(id => squads.All(l => l.Id != id)).Select(id => $"unknown squad '{id}'"));
        var factions = spawns.Select(s => squads.FirstOrDefault(l => l.Id == s.Squad)?.Faction).Where(f => f != null).Distinct().ToList();
        if (factions.Count > 1)
            problems.Add($"mixes the factions {string.Join(", ", factions)}");

        var ofVariants = squads.Where(l => l.Variants.Any()).Select(l => l.Id).ToList();
        if (dto.Ambient)
            problems.AddRange(spawns.Select(s => s.Squad).Distinct().Where(ofVariants.Contains)
                .Select(id => $"squad '{id}' fields variants, so the force can't be ambient"));

        errors.AddRange(problems.Select(p => $"force '{dto.Id}': {p}"));
        return new ForceDefinition(dto.Id, factions.FirstOrDefault() ?? "", dto.Ambient, start, reinforcements);
    }

    // A start spawn that doesn't respawn is a target unless it says otherwise; a spawn that respawns can't be one.
    private static SpawnDefinition ToSpawn(SpawnDto dto, string entry, bool start, List<string> problems)
    {
        var count = Count(dto.Count, entry, problems);
        var at = Placement(dto.At, entry, problems);
        var order = Order(dto.Order, entry, problems);
        var entryKind = Entry(dto.Entry, entry, problems);
        ForceRespawn? respawn = null;
        if (dto.Respawn != null)
        {
            if (dto.Respawn.DelaySeconds < 0)
                problems.Add($"{entry}: respawn.delaySeconds can't be negative");
            respawn = new ForceRespawn(Times(dto.Respawn.Times, $"{entry}: respawn", problems), dto.Respawn.DelaySeconds);
        }

        if (dto.Target == true && respawn != null)
            problems.Add($"{entry}: a spawn that respawns can't be a target");
        if (dto.Tag == "")
            problems.Add($"{entry}: tag can't be empty");
        else if (dto.Tag != null && respawn != null)
            problems.Add($"{entry}: a spawn that respawns can't have a tag");
        CheckColumn(order, dto, entry, problems);
        CheckAroundSites(at, order, entryKind, entry, problems);
        if (order == ForceOrder.Shell && dto.Tag != ForceSpawn.GunTag)
            problems.Add($"{entry}: a spawn that is to shell needs tag '{ForceSpawn.GunTag}'");
        return new SpawnDefinition(dto.Squad, count, at, order, respawn, dto.Target ?? (start && respawn == null), entryKind, dto.Tag, dto.Speed ?? 1,
            OnContact(order, dto, entry, problems), dto.Column);
    }

    private static ReinforcementDefinition ToReinforcement(ReinforcementDto dto, string entry, List<string> problems)
    {
        var spawn = ToSpawn(dto, entry, false, problems);
        var when = Trigger(dto.When, entry, problems);
        var times = Times(dto.Times, entry, problems);
        if (times != 1 && !when.Repeats)
            problems.Add($"{entry}: when {Key(when.Kind)} can happen only once, so times must be 1");
        if (dto.DelaySeconds < 0)
            problems.Add($"{entry}: delaySeconds can't be negative");
        problems.AddRange(BriefingText.Problems(dto.Notice ?? "", BriefingText.Always).Select(e => $"{entry}: notice: {e}"));
        return new ReinforcementDefinition(spawn, when, times, dto.DelaySeconds, string.IsNullOrWhiteSpace(dto.Notice) ? null : dto.Notice);
    }

    private static IntRange Count(JToken? token, string entry, List<string> problems)
    {
        IntRange count;
        if (IsAbsent(token))
            return new IntRange(1, 1);
        if (token!.Type == JTokenType.Integer)
            count = new IntRange(token.Value<int>(), token.Value<int>());
        else if (token.Type == JTokenType.Object && ToObject<RangeDto>(token, entry, problems) is { } range)
            count = new IntRange(range.Min, range.Max);
        else
        {
            problems.Add($"{entry}: count must be a number or a range");
            return new IntRange(1, 1);
        }

        if (count.Min < 0 || count.Max < Math.Max(1, count.Min))
            problems.Add($"{entry}: count must be at least 1, or a range from at least 0 up to at least 1");
        return count;
    }

    // 1 when absent; null for "forever".
    internal static int? Times(JToken? token, string entry, List<string> problems)
    {
        if (IsAbsent(token))
            return 1;
        if (token!.Type == JTokenType.Integer && token.Value<int>() >= 1)
            return token.Value<int>();
        if (token.Type == JTokenType.String && token.Value<string>() == Forever)
            return null;
        problems.Add($"{entry}: times must be at least 1 or \"{Forever}\"");
        return 1;
    }

    internal static ForcePlacement Placement(string? at, string entry, List<string> problems)
    {
        if (at == null)
            return ForcePlacement.Sectors;
        if (ForcePlacement.Parse(at) is { } placement)
            return placement;
        problems.Add($"{entry}: unknown at '{at}'; expected sectors, waveArea, nearObjective:<id>, nearExtraction, nearPlayer, ahead, sector:<name>, objectives, site, points, point:<name> or aroundSites");
        return ForcePlacement.Sectors;
    }

    internal static ForceOrder Order(string? order, string entry, List<string> problems)
    {
        switch (order)
        {
            case null or "defend":
                return ForceOrder.Defend;
            case "reinforce":
                return ForceOrder.Reinforce;
            case "hunt":
                return ForceOrder.Hunt;
            case "convoy":
                return ForceOrder.Convoy;
            case "escort":
                return ForceOrder.Escort;
            case "assault":
                return ForceOrder.Assault;
            case "guard":
                return ForceOrder.Guard;
            case "patrol":
                return ForceOrder.Patrol;
            case "hold":
                return ForceOrder.Hold;
            case "shell":
                return ForceOrder.Shell;
            default:
                problems.Add($"{entry}: unknown order '{order}'; expected defend, reinforce, hunt, convoy, escort, assault, guard, patrol, hold or shell");
                return ForceOrder.Defend;
        }
    }

    // Round the sites come guns, over the ground, and pods; guns stand nowhere else.
    internal static void CheckAroundSites(ForcePlacement at, ForceOrder order, ForceEntry kind, string entry, List<string> problems)
    {
        var around = at.Kind == ForcePlacementKind.AroundSites;
        if (order == ForceOrder.Shell && !around)
            problems.Add($"{entry}: a spawn that is to shell needs at aroundSites");
        else if (order == ForceOrder.Shell && kind != ForceEntry.Ground)
            problems.Add($"{entry}: a spawn that is to shell enters by the ground");
        else if (around && order != ForceOrder.Shell && kind != ForceEntry.Pod)
            problems.Add($"{entry}: at aroundSites is for entry pod and order shell");
    }

    // A convoy or escort spawn has no place of its own, and only one has a speed, a column and reactions to contact.
    internal static void CheckColumn(ForceOrder order, ColumnDto dto, string entry, List<string> problems)
    {
        var column = order is ForceOrder.Convoy or ForceOrder.Escort;
        if (column && dto.At != null)
            problems.Add($"{entry}: a convoy or escort spawn enters at its route's start, so it has no at");
        if (dto.Speed != null && !column)
            problems.Add($"{entry}: speed is only for convoy and escort spawns");
        else if (dto.Speed is <= 0 or > MaxSpeed)
            problems.Add($"{entry}: speed must be above 0 and at most {MaxSpeed}");
        if (dto.Column != null && !column)
            problems.Add($"{entry}: column is only for convoy and escort spawns");
        else if (dto.Column == "")
            problems.Add($"{entry}: column can't be empty");
    }

    // What a convoy or escort spawn does from contact on.
    internal static ContactReaction? OnContact(ForceOrder order, ColumnDto dto, string entry, List<string> problems)
    {
        if (dto.OnContact is not { } reaction)
            return null;
        if (order is not (ForceOrder.Convoy or ForceOrder.Escort))
            problems.Add($"{entry}: onContact is only for convoy and escort spawns");
        if (reaction is { Speed: null, Split: null, Hunt: null })
            problems.Add($"{entry}: onContact needs speed, split or hunt");
        if (reaction.Speed is <= 0 || reaction.Speed * (dto.Speed ?? 1) > MaxSpeed)
            problems.Add($"{entry}: onContact speed must be above 0 and, times the spawn's speed, at most {MaxSpeed}");
        if (reaction.Split != null && order == ForceOrder.Escort)
            problems.Add($"{entry}: onContact split is only for convoy spawns");
        if (reaction.Split is { FromDifficulty: < 1 or > 10 })
            problems.Add($"{entry}: onContact split fromDifficulty must be from 1 to 10");
        if (reaction.Hunt != null && order == ForceOrder.Convoy)
            problems.Add($"{entry}: onContact hunt is only for escort spawns");
        if (reaction.Hunt is <= 0 or > 1)
            problems.Add($"{entry}: onContact hunt must be above 0 and at most 1");
        return new ContactReaction(reaction.Speed ?? 1, reaction.Split?.FromDifficulty, reaction.Hunt ?? 0);
    }

    internal static ForceEntry Entry(string? kind, string entry, List<string> problems)
    {
        switch (kind)
        {
            case null or "ground":
                return ForceEntry.Ground;
            case "pod":
                return ForceEntry.Pod;
            default:
                problems.Add($"{entry}: unknown entry '{kind}'; expected ground or pod");
                return ForceEntry.Ground;
        }
    }

    internal static ForceTrigger Trigger(WhenDto? when, string entry, List<string> problems)
    {
        var triggers = new List<(ForceTrigger Trigger, bool Valid)>();
        if (when != null)
        {
            if (when.AfterSeconds is { } after)
                triggers.Add((new ForceTrigger(ForceTriggerKind.AfterSeconds, after), after >= 0));
            if (when.EverySeconds is { } every)
                triggers.Add((new ForceTrigger(ForceTriggerKind.EverySeconds, every), every > 0));
            if (when.ObjectiveCompleted is { } completed)
                triggers.Add((new ForceTrigger(ForceTriggerKind.ObjectiveCompleted, Objective: completed), completed != ""));
            if (when.ObjectiveFailed is { } failed)
                triggers.Add((new ForceTrigger(ForceTriggerKind.ObjectiveFailed, Objective: failed), failed != ""));
            if (when.ObjectiveGroup is { } group)
                triggers.Add((new ForceTrigger(ForceTriggerKind.ObjectiveGroup, group), group >= 1));
            if (when.ExtractionAvailable is { } extraction)
                triggers.Add((new ForceTrigger(ForceTriggerKind.ExtractionAvailable), extraction));
            if (when.NearExtraction is { } radius)
                triggers.Add((new ForceTrigger(ForceTriggerKind.NearExtraction, radius), radius > 0));
            if (when.EnemiesAtMost is { } enemies)
                triggers.Add((new ForceTrigger(ForceTriggerKind.EnemiesAtMost, enemies), enemies >= 0));
            if (when.ForceDestroyedPercent is { } destroyed)
                triggers.Add((new ForceTrigger(ForceTriggerKind.ForceDestroyedPercent, destroyed), destroyed is >= 1 and <= 100));
            if (when.UnitHealthBelowPercent is { } health)
                triggers.Add((new ForceTrigger(ForceTriggerKind.UnitHealthBelowPercent, health), health is >= 1 and <= 100));
            if (when.SquadmateLost is { } lost)
                triggers.Add((new ForceTrigger(ForceTriggerKind.SquadmateLost), lost));
            if (when.Contact is { } contact)
                triggers.Add((new ForceTrigger(ForceTriggerKind.Contact), contact));
            if (when.ObjectiveTaken is { } taken)
                triggers.Add((new ForceTrigger(ForceTriggerKind.ObjectiveTaken, Objective: taken), taken != ""));
        }

        if (triggers.Count != 1)
        {
            problems.Add($"{entry}: when needs exactly one of {string.Join(", ", Enum.GetValues(typeof(ForceTriggerKind)).Cast<ForceTriggerKind>().Select(Key))}");
            return new ForceTrigger(ForceTriggerKind.AfterSeconds);
        }

        if (!triggers[0].Valid)
            problems.Add($"{entry}: when {Key(triggers[0].Trigger.Kind)} has an invalid value");
        return triggers[0].Trigger;
    }

    private static IEnumerable<string> Check(ContractTemplate template, IReadOnlyList<ForceDefinition> forces, IReadOnlyList<ForceSquad> squads)
    {
        foreach (var id in template.Forces)
        {
            var force = forces.FirstOrDefault(f => f.Id == id);
            if (force == null)
            {
                yield return $"unknown force '{id}'";
                continue;
            }

            if (!template.Targets.Contains(force.Faction))
                yield return $"force '{id}' fields faction '{force.Faction}', which isn't one of its targets";
            foreach (var objective in force.ObjectiveIds().Where(o => template.Objectives.All(t => t.Id != o)))
                yield return $"force '{id}' names objective '{objective}', which it doesn't have";
            var placements = force.Start.Select(s => s.At).Concat(force.Reinforcements.Select(r => r.Spawn.At)).ToList();
            foreach (var objective in placements.Select(ForceDefinition.ObjectiveOf).Where(o => o != null && template.HasNoPlace(o)).Distinct())
                yield return $"force '{id}' spawns near objective '{objective}', a {template.KindName(objective!)} objective, which has no place";
            foreach (var lacks in placements.Select(template.Lacks).Where(l => l != null).Distinct())
                yield return $"force '{id}' spawns at {lacks}, which it doesn't have";
        }

        foreach (var error in CheckUnits(template, forces, squads).Concat(CheckCleared(template, forces)))
            yield return error;
    }

    // Every hand-written force of a template with an objective that counts units has units it counts, which for a required one
    // don't all come after it, and as many as it needs, all of them certain for a need. A target without a force leaves them to
    // the template's recipe (ForceRecipeFile).
    private static IEnumerable<string> CheckUnits(ContractTemplate template, IReadOnlyList<ForceDefinition> forces, IReadOnlyList<ForceSquad> squads)
    {
        var listed = template.Forces.Select(id => forces.FirstOrDefault(f => f.Id == id)).Where(f => f != null).Select(f => f!).ToList();
        var needsForces = template.Forces.Count > 0 && template.Recipe is (null or ContractTemplate.NoRecipe);
        foreach (var objective in template.Objectives.Where(o => o.Spec is { CountsUnits: true }))
        {
            var spec = objective.Spec!;
            var tag = spec.Tag;
            var named = $"{template.KindName(objective.Id)} objective '{objective.Id}'";
            foreach (var faction in template.Targets.Where(t => needsForces && listed.All(f => f.Faction != t)))
                yield return $"{named}: no force for target faction '{faction}'";
            foreach (var force in listed.Where(f => template.Targets.Contains(f.Faction) && !f.Fields(tag)))
                yield return $"{named}: force '{force.Id}' has no {Counted(tag)}";
            foreach (var force in listed.Where(f => template.Targets.Contains(f.Faction) && f.Fields(tag)))
            {
                bool Counts(SpawnDefinition spawn) => ForceSpawn.Counts(tag, spawn.Target, spawn.Tag);
                var waves = force.Reinforcements.Where(r => Counts(r.Spawn)).Select(r => r.When).ToList();
                var difficulty = template.Difficulty.Min;
                var fielded = force.Counted(objective, difficulty, squads);
                if (!force.Start.Any(Counts) && ComeAfter(waves, objective, template))
                    yield return $"{named}: force '{force.Id}' fields what it counts only after the objective";
                else if (MayNeverCome(waves, objective) is { } wave)
                    yield return $"{named}: force '{force.Id}' {wave}";
                else if (fielded < spec.NeedsUnits)
                    yield return $"{named}: force '{force.Id}' {TooFew(fielded, spec, difficulty)}";
            }
        }
    }

    /// <summary>
    ///     What a force does, as content errors name it, when one of <paramref name="triggers" />, those of the waves
    ///     <paramref name="objective" /> counts, isn't certain to fire while it has a need: it would wait for units that may
    ///     never come. Null when none.
    /// </summary>
    internal static string? MayNeverCome(IEnumerable<ForceTrigger> triggers, ObjectiveOption objective) =>
        objective.Spec!.Need != null && triggers.FirstOrDefault(when => !when.IsCertain(objective.Stage)) is { } uncertain
            ? $"has a wave it counts that may never come, on {Key(uncertain.Kind)}; a need takes afterSeconds, everySeconds or a stage already started"
            : null;

    /// <summary>What a force does, as content errors name it, that fields too few units for an objective.</summary>
    internal static string TooFew(int fielded, ObjectiveSpec spec, int difficulty) =>
        $"fields {fielded} of the {spec.NeedsUnits} units it needs at difficulty {difficulty}";

    // A protect objective until cleared completes once the force has fielded its units, nothing more can arrive and none
    // is left, so every contract of the template fields a finite force. A required one also holds up what comes after it,
    // so a reinforcement waiting on that (its own outcome, any or required outcomes, the extraction, later stages and
    // their objectives) would stay armed until it resolves and keep the area from ever being safe. A bonus one completes
    // with the mission at the latest, so nothing waits on it for good. In a template without stages, an objective id of
    // the mission in a later group than the objectives the game mode adds would hold it up too, but the content doesn't
    // say which group a mission objective is in, so that isn't checked.
    private static IEnumerable<string> CheckCleared(ContractTemplate template, IReadOnlyList<ForceDefinition> forces)
    {
        var listed = template.Forces.Select(id => forces.FirstOrDefault(f => f.Id == id)).Where(f => f != null).Select(f => f!).ToList();
        foreach (var objective in template.Objectives.Where(o => o.Spec?.Protect is { UntilCleared: true }))
        {
            foreach (var faction in template.Targets.Where(t => listed.All(f => f.Faction != t)))
                yield return $"protect objective '{objective.Id}': no force for target faction '{faction}'";
            foreach (var force in listed.Where(f => !f.IsFinite))
                yield return $"protect objective '{objective.Id}': force '{force.Id}' isn't finite, so the area is never cleared";
            foreach (var (force, reinforcement) in listed.SelectMany(f => f.Reinforcements.Select(r => (f, r))))
            {
                if (objective.Required && WaitsOn(reinforcement.When, objective, template))
                    yield return $"protect objective '{objective.Id}': force '{force.Id}' reinforcement '{reinforcement.Spawn.Squad}' " +
                                 $"waits for {Key(reinforcement.When.Kind)}, which comes only after the objective, so the area is never cleared";
            }
        }
    }

    // True when a firing of the trigger waits for a required objective, whatever fires it before.
    private static bool WaitsOn(ForceTrigger when, ObjectiveOption objective, ContractTemplate template) =>
        Causes(when, template) is { } causes ? causes.Any(o => HeldUp(o, objective)) : FollowsStage(when, objective);

    /// <summary>A spawn a destroy objective of <paramref name="tag" /> counts, as content errors name it.</summary>
    internal static string Counted(string? tag) => tag == null ? "target spawn" : $"spawn tagged '{tag}'";

    /// <summary>True when <paramref name="objective" /> is required and all of <paramref name="triggers" /> fire only after it.</summary>
    internal static bool ComeAfter(IEnumerable<ForceTrigger> triggers, ObjectiveOption objective, ContractTemplate template) =>
        objective.Required && triggers.All(when => ComesAfter(when, objective, template));

    // True when the trigger fires only after a required objective.
    private static bool ComesAfter(ForceTrigger when, ObjectiveOption objective, ContractTemplate template) =>
        Causes(when, template) is { } causes ? causes.All(o => HeldUp(o, objective)) : FollowsStage(when, objective);

    // The objectives of the template that can fire an objective trigger, or null for the other kinds.
    private static List<ObjectiveOption>? Causes(ForceTrigger when, ContractTemplate template) =>
        when.Kind is ForceTriggerKind.ObjectiveCompleted or ForceTriggerKind.ObjectiveFailed or ForceTriggerKind.ObjectiveTaken
            ? template.Objectives
                .Where(o => when.ObjectiveId == null ? when.Objective == ForceTrigger.Any || o.Required : o.Id == when.ObjectiveId)
                .ToList()
            : null;

    private static bool HeldUp(ObjectiveOption other, ObjectiveOption objective) => other.Id == objective.Id || other.Stage > objective.Stage;

    private static bool FollowsStage(ForceTrigger when, ObjectiveOption objective) => when.Kind switch
    {
        ForceTriggerKind.ExtractionAvailable or ForceTriggerKind.NearExtraction => true,
        ForceTriggerKind.ObjectiveGroup => when.Value > objective.Stage,
        _ => false
    };

    private static T? ToObject<T>(JToken token, string entry, List<string> problems) where T : class
    {
        try
        {
            return token.ToObject<T>(Serializer);
        }
        catch (JsonException e)
        {
            problems.Add($"{entry}: {e.Message}");
            return null;
        }
    }

    private static bool IsAbsent(JToken? token) => token == null || token.Type == JTokenType.Null;

    internal static string Key(ForceTriggerKind kind) => char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString().Substring(1);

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

    private static ForceFile Failed(string error) => new(null, [error], []);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<SquadDto>? Squads { get; set; }
        public List<ForceDto>? Forces { get; set; }
    }

    private sealed class SquadDto
    {
        public string Id { get; set; } = "";
        public string Faction { get; set; } = "";
        public List<string>? Groups { get; set; }
    }

    private sealed class ForceDto
    {
        public string Id { get; set; } = "";
        public bool Ambient { get; set; }
        public List<SpawnDto>? Start { get; set; }
        public List<ReinforcementDto>? Reinforcements { get; set; }
    }

    // A spawn's place, and what a convoy or escort spawn takes.
    internal class ColumnDto
    {
        public string? At { get; set; }
        public double? Speed { get; set; }
        public string? Column { get; set; }
        public OnContactDto? OnContact { get; set; }
    }

    internal sealed class OnContactDto
    {
        public double? Speed { get; set; }
        public SplitDto? Split { get; set; }
        public double? Hunt { get; set; }
    }

    internal sealed class SplitDto
    {
        public int FromDifficulty { get; set; } = 1;
    }

    private class SpawnDto : ColumnDto
    {
        public string Squad { get; set; } = "";
        public JToken? Count { get; set; }
        public string? Order { get; set; }
        public RespawnDto? Respawn { get; set; }
        public bool? Target { get; set; }
        public string? Entry { get; set; }
        public string? Tag { get; set; }
    }

    private sealed class ReinforcementDto : SpawnDto
    {
        public WhenDto? When { get; set; }
        public JToken? Times { get; set; }
        public double DelaySeconds { get; set; }
        public string? Notice { get; set; }
    }

    internal sealed class RespawnDto
    {
        public JToken? Times { get; set; }
        public double DelaySeconds { get; set; }
    }

    private sealed class RangeDto
    {
        public int Min { get; set; }
        public int Max { get; set; }
    }

    internal sealed class WhenDto
    {
        public double? AfterSeconds { get; set; }
        public double? EverySeconds { get; set; }
        public string? ObjectiveCompleted { get; set; }
        public string? ObjectiveFailed { get; set; }
        public int? ObjectiveGroup { get; set; }
        public bool? ExtractionAvailable { get; set; }
        public double? NearExtraction { get; set; }
        public int? EnemiesAtMost { get; set; }
        public int? ForceDestroyedPercent { get; set; }
        public int? UnitHealthBelowPercent { get; set; }
        public bool? SquadmateLost { get; set; }
        public bool? Contact { get; set; }
        public string? ObjectiveTaken { get; set; }
    }
}
