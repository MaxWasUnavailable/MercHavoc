using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A parsed twist file: JSON with a <c>schemaVersion</c>, the <c>chance</c> of a contract having a twist and the
///     <c>twists</c>. A twist makes one change: <c>timeLimitMinutes</c>, <c>maxSquadmates</c> or <c>objective</c>, which are
///     terms and take a <c>label</c>, or <c>reinforcement</c> or <c>lastOrder</c>, which are events. Conditions are those of
///     briefing lines, and <c>except</c> lists templates; an objective is written as a template's, a reinforcement as a recipe's. Comments are allowed and
///     unknown fields are errors. A twist with a problem leaves out only itself.
/// </summary>
public sealed class TwistFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private const string NoPlaceOfAMap = "a twist names no sector or site";

    private static readonly JsonSerializer Serializer = ContractFile.TemplateSerializer;

    private TwistFile(TwistContent? content, IReadOnlyList<string> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>The content, with the twists that have no problems; null if the file as a whole can't be read.</summary>
    public TwistContent? Content { get; }

    /// <summary>Problems found in the file, a twist's with its line.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses a twist file whose conditions refer to <paramref name="contracts" /> and whose reinforcements to the squad
    ///     patterns of <paramref name="recipes" />. Problems are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static TwistFile Parse(string json, ContractContent contracts, ForceRecipes? recipes)
    {
        FileDto file;
        try
        {
            using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
            file = JObject.Load(reader).ToObject<FileDto>(Serializer)!;
        }
        catch (JsonException e)
        {
            return Failed($"Invalid twist file: {ContractFile.OneLine(e)}");
        }

        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported twist file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Chance is not { } chance || chance is not (>= 0 and <= 1))
            return Failed("chance must be from 0 to 1");

        if (file.Twists is not { Count: > 0 })
            return Failed("there are no twists");

        var known = BriefingCondition.Known(contracts);
        var errors = new List<string>();
        var twists = new List<Twist>();
        var ids = new HashSet<string>();
        foreach (var entry in file.Twists)
        {
            var problems = new List<string>();
            var id = (entry as JObject)?.GetValue(nameof(TwistDto.Id), StringComparison.OrdinalIgnoreCase)?.ToString() ?? "";
            var twist = ToTwist(entry, known, recipes, problems);
            if (id != "" && !ids.Add(id))
                problems.Add("its id is used twice");
            errors.AddRange(problems.Select(p => $"line {((IJsonLineInfo)entry).LineNumber}: twist '{id}': {p}"));
            if (twist != null && problems.Count == 0)
                twists.Add(twist);
        }

        return new TwistFile(new TwistContent(chance, twists), errors);
    }

    private static Twist? ToTwist(JToken entry, IReadOnlyDictionary<string, HashSet<string>?> known, ForceRecipes? recipes, List<string> problems)
    {
        TwistDto dto;
        try
        {
            dto = entry is JObject ? entry.ToObject<TwistDto>(Serializer)! : throw new JsonSerializationException("a twist must be an object");
        }
        catch (JsonException e)
        {
            problems.Add(ContractFile.OneLine(e));
            return null;
        }
        catch (OverflowException)
        {
            problems.Add("a number is too large");
            return null;
        }

        if (!ContentId.IsValid(dto.Id))
            problems.Add($"id: {ContentId.Rule}");
        if (dto.Weight < 1)
            problems.Add("weight must be at least 1");
        if (!(dto.Pay > 0))
            problems.Add("pay must be positive");
        var when = BriefingLineDto.Condition(dto.When, known, problems);

        var except = dto.Except ?? [];
        problems.AddRange(except.Where(id => known["template"]?.Contains(id) == false).Select(id => $"except: there is no template '{id}'"));

        var changes = ToChanges(dto, recipes, problems).ToList();
        if (changes.Count != 1)
        {
            problems.Add("needs exactly one of timeLimitMinutes, maxSquadmates, objective, reinforcement and lastOrder");
            return null;
        }

        var label = string.IsNullOrWhiteSpace(dto.Label) ? null : dto.Label;
        if (changes[0].IsTerm && label == null)
            problems.Add("a term is shown on the board, so it needs a label");
        if (!changes[0].IsTerm && label != null)
            problems.Add("an event is met in play, so it takes no label");
        if (label?.IndexOfAny(['{', '}']) >= 0)
            problems.Add("label takes no placeholders");
        return new Twist(dto.Id, label, dto.Weight, dto.Pay, when, except, changes[0]);
    }

    private static IEnumerable<TwistChange> ToChanges(TwistDto dto, ForceRecipes? recipes, List<string> problems)
    {
        if (dto.TimeLimitMinutes is { } limit)
        {
            if (limit.Min < 1 || limit.Min > limit.Max)
                problems.Add("timeLimitMinutes must be a range from at least 1");
            yield return new TimeLimitTwist(new IntRange(limit.Min, limit.Max));
        }

        if (dto.MaxSquadmates is { } squadmates)
        {
            if (squadmates < 0)
                problems.Add("maxSquadmates can't be negative");
            yield return new SquadTwist(squadmates);
        }

        if (dto.Objective != null)
            yield return new ObjectiveTwist(ToObjective(dto.Objective, 1, problems));
        if (dto.LastOrder != null)
            yield return new LastOrderTwist(ToObjective(dto.LastOrder, LastOrderTwist.Stage, problems));
        if (dto.Reinforcement != null)
            yield return new ReinforcementTwist(ToReinforcement(dto.Reinforcement, recipes, problems));
    }

    // A bonus objective that fits any map and force: it names no place of a map's own, counts no units and protects nothing.
    private static ObjectiveOption ToObjective(ContractFile.ObjectiveDto dto, int stage, List<string> problems)
    {
        var entry = $"objective '{dto.Id}'";
        if (dto.Id == "")
            problems.Add("an objective needs an id");
        if (dto.Required)
            problems.Add($"{entry}: a twist's objective is a bonus objective");
        if (dto.Kind is not ("reach" or "work" or "recover"))
            problems.Add($"{entry}: kind must be reach, work or recover");
        if (dto.Stage != 1)
            problems.Add($"{entry}: a twist's objective takes no stage");

        dto.Stage = stage;
        var objective = ContractFile.ToOption(dto, [], problems);
        if (new[] { objective.Spec?.Place, objective.Spec?.DeliverTo }.Any(IsOfAMap))
            problems.Add($"{entry}: {NoPlaceOfAMap}");
        var texts = new (string Field, string? Text)[]
        {
            ("label", objective.Label), ("label", objective.Spec?.DeliverLabel), ("prompt", objective.Spec?.Prompt), ("notice", objective.Notice)
        };
        problems.AddRange(texts.SelectMany(t => BriefingText.Problems(t.Text ?? "", BriefingText.Always).Select(e => $"{entry}: {t.Field}: {e}")));
        return objective;
    }

    // Finite and no target, as it comes on top of the contract's force.
    private static RecipeReinforcement ToReinforcement(ForceRecipeFile.ReinforcementDto dto, ForceRecipes? recipes, List<string> problems)
    {
        const string entry = "reinforcement";
        var reinforcement = ForceRecipeFile.ToReinforcement(dto, entry, recipes?.Patterns ?? [], problems);
        if (reinforcement.Times == null || reinforcement.Spawn.Respawn is { Times: null })
            problems.Add($"{entry}: times and respawn can't be \"{ForceFile.Forever}\"");
        if (reinforcement.Spawn.Target)
            problems.Add($"{entry}: can't be a target");
        if (reinforcement.Spawn.Tag != null)
            problems.Add($"{entry}: can't have a tag");
        if (IsOfAMap(reinforcement.Spawn.At))
            problems.Add($"{entry}: {NoPlaceOfAMap}");
        return reinforcement;
    }

    private static bool IsOfAMap(ForcePlacement? place) => place is { Kind: ForcePlacementKind.Sector or ForcePlacementKind.Site };

    private static TwistFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public double? Chance { get; set; }
        public JArray? Twists { get; set; }
    }

    private sealed class TwistDto
    {
        [JsonProperty(Required = Required.DisallowNull)]
        public string Id { get; set; } = "";

        public string? Label { get; set; }
        public int Weight { get; set; } = 1;
        public double Pay { get; set; } = 1;
        public Dictionary<string, JToken>? When { get; set; }
        public List<string>? Except { get; set; }
        public ContractFile.RangeDto? TimeLimitMinutes { get; set; }
        public int? MaxSquadmates { get; set; }
        public ContractFile.ObjectiveDto? Objective { get; set; }
        public ForceRecipeFile.ReinforcementDto? Reinforcement { get; set; }
        public ContractFile.ObjectiveDto? LastOrder { get; set; }
    }
}
