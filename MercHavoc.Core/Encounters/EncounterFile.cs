using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Worlds;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Encounters;

/// <summary>
///     The parsed files of the encounter folder: each JSON with a <c>schemaVersion</c>, the <c>flags</c> it declares and its
///     <c>encounters</c>. A flag counts in every file. An encounter with a problem is left out and the others stay.
/// </summary>
public sealed class EncounterFile
{
    /// <summary>The name of the folder next to the other content.</summary>
    public const string FolderName = "encounters";

    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The most words of a text or an outcome.</summary>
    public const int MaxWords = 45;

    /// <summary>The most characters of a choice.</summary>
    public const int MaxChoiceLength = 40;

    private static readonly IReadOnlyCollection<string> TextPlaceholders = [EncounterSituation.SectorPlaceholder, .. BriefingText.Placeholders];
    private static readonly IReadOnlyCollection<string> PlainPlaceholders = [EncounterSituation.SectorPlaceholder];

    private EncounterFile(EncounterContent content, IReadOnlyList<string> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>The encounters without a problem.</summary>
    public EncounterContent Content { get; }

    /// <summary>Problems found, each with its file and line.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses <paramref name="files" />, whose encounters refer to <paramref name="world" /> and <paramref name="contracts" />. Nothing is thrown.</summary>
    public static EncounterFile Parse(IEnumerable<(string Source, string Text)> files, World world, ContractContent contracts)
    {
        var errors = new List<string>();
        var read = new List<(string Source, FileDto File, ContentLines Lines)>();
        foreach (var (source, text) in files)
        {
            var (file, lines, problems) = ContentLines.Open<FileDto>(text, CurrentSchemaVersion);
            errors.AddRange(problems.Select(problem => $"{source}: {problem}"));
            if (file != null)
                read.Add((source, file, lines!));
        }

        var flags = new List<EncounterFlag>();
        foreach (var (_, file, lines) in read)
            ReadFlags(file, lines, flags);

        var known = EncounterSituation.Known(world, contracts, flags.Select(flag => flag.Id).ToList());
        var encounters = new List<Encounter>();
        foreach (var (_, file, lines) in read)
        {
            for (var i = 0; i < (file.Encounters?.Count ?? 0); i++)
            {
                if (new Reader(lines, known, contracts, $"encounters[{i}]").Read(file.Encounters![i], encounters) is { } encounter)
                    encounters.Add(encounter);
            }
        }

        errors.AddRange(read.SelectMany(r => r.Lines.Errors.Select(error => $"{r.Source}: {error}")));
        return new EncounterFile(new EncounterContent(encounters, flags, world.Encounters), errors);
    }

    private static void ReadFlags(FileDto file, ContentLines lines, ICollection<EncounterFlag> flags)
    {
        foreach (var (id, token) in (file.Flags ?? []).Select(flag => (flag.Key, flag.Value)))
        {
            var path = $"flags['{id}']";
            var flag = token is JObject json ? lines.To(json, typeof(FlagDto), path) as FlagDto : new FlagDto { Text = token.Type == JTokenType.String ? (string?)token : null };
            if (flag == null)
                continue;
            var problem = !ContentId.IsValid(id) ? ContentId.Rule
                : flags.Any(other => other.Id == id) ? "is declared twice"
                : string.IsNullOrWhiteSpace(flag.Text) ? "needs a text"
                : flag.Days < 1 ? "days must be at least 1"
                : null;
            if (problem == null)
                flags.Add(new EncounterFlag(id, flag.Text!, flag.Days));
            else
                lines.Report(path, problem);
        }
    }

    // Reads one encounter and reports its problems.
    private sealed class Reader(ContentLines lines, KnownFacts known, ContractContent contracts, string root)
    {
        private string _name = "";

        public Encounter? Read(JObject json, IReadOnlyCollection<Encounter> others)
        {
            var before = lines.Errors.Count;
            _name = json.GetValue("id", StringComparison.OrdinalIgnoreCase)?.ToString() ?? "";
            Encounter? encounter = null;
            try
            {
                if (lines.To(json, typeof(EncounterDto), root) is EncounterDto dto)
                    encounter = ToEncounter(dto, others);
            }
            catch (Exception e) when (e is JsonException or OverflowException)
            {
                Report("", "has a number that is too large");
            }

            return lines.Errors.Count == before ? encounter : null;
        }

        private Encounter ToEncounter(EncounterDto dto, IReadOnlyCollection<Encounter> others)
        {
            Require(ContentId.IsValid(dto.Id ?? ""), ".id", ContentId.Rule);
            Require(others.All(e => e.Id != dto.Id), ".id", "is used by another encounter");
            Require(!string.IsNullOrWhiteSpace(dto.Title), ".title", "is required");
            Require(dto.With == null || contracts.Faction(dto.With) != null, ".with", $"there is no faction '{dto.With}'");
            Require(dto.Weight >= 1, ".weight", "must be at least 1");

            var when = Condition(dto.When, "");
            var text = (dto.Text ?? []).Select((line, i) => Line(line, $".text[{i}]")).OfType<BriefingLine>().ToList();
            Require(text.Any(line => line.When.Count == 0 && BriefingText.Names(line.Text)!.All(PlainPlaceholders.Contains)), ".text",
                $"needs a line without conditions and without a placeholder but {{{EncounterSituation.SectorPlaceholder}}}");

            var choices = (dto.Choices ?? []).Select((choice, i) => Choice(choice, when, $".choices[{i}]")).ToList();
            Require(choices.Count is 2 or 3, ".choices", "must be 2 or 3");
            Require(choices.Any(choice => choice.When.Count == 0), ".choices", "needs one without conditions");
            return new Encounter(dto.Id ?? "", dto.Title ?? "", dto.With, Moments(dto.At), dto.Weight, when, text, choices);
        }

        private IReadOnlyList<EncounterMoment> Moments(JToken? token)
        {
            var names = token is JArray list ? list.Select(name => name.ToString()).ToList() : token == null ? [] : [token.ToString()];
            var moments = Enum.GetValues(typeof(EncounterMoment)).Cast<EncounterMoment>().Where(m => names.Contains(m.ToString().ToLowerInvariant())).ToList();
            Require(names.Count > 0 && moments.Count == names.Count, ".at", "must be travel, arrival, waiting or a list of them");
            return moments;
        }

        private BriefingLine? Line(BriefingLineDto? dto, string path)
        {
            var problems = new List<string>();
            var line = (dto ?? new BriefingLineDto()).ToLine(known, TextPlaceholders, problems);
            problems.ForEach(problem => Report(path, problem));
            Require(Words(dto?.Text) <= MaxWords, path, $"has more than {MaxWords} words");
            return line;
        }

        private FactCondition Condition(Dictionary<string, JToken>? when, string path)
        {
            var problems = new List<string>();
            var condition = known.Read(when, problems);
            problems.ForEach(problem => Report($"{path}.when", problem));
            return condition;
        }

        private EncounterChoice Choice(ChoiceDto? dto, FactCondition encounter, string path)
        {
            dto ??= new ChoiceDto();
            Plain(dto.Text, $"{path}.text");
            Require((dto.Text?.Length ?? 0) <= MaxChoiceLength, $"{path}.text", $"has more than {MaxChoiceLength} letters");
            var when = Condition(dto.When, path);
            Require(dto.Outcomes is { Count: > 0 }, $"{path}.outcomes", "needs one");
            var contested = new[] { encounter, when }.Any(c => c.Values.TryGetValue("contested", out var values) && values.All(v => v == "yes"));
            return new EncounterChoice(dto.Text ?? "", when, (dto.Outcomes ?? []).Select((outcome, i) => Outcome(outcome, contested, $"{path}.outcomes[{i}]")).ToList());
        }

        private EncounterOutcome Outcome(OutcomeDto? dto, bool contested, string path)
        {
            dto ??= new OutcomeDto();
            Plain(dto.Text, $"{path}.text");
            Require(Words(dto.Text) <= MaxWords, $"{path}.text", $"has more than {MaxWords} words");
            Require(dto.Weight >= 1, $"{path}.weight", "must be at least 1");
            var effects = new List<EncounterEffect>();
            for (var i = 0; i < (dto.Effects?.Count ?? 0); i++)
            {
                if (Effect(dto.Effects![i] ?? new EffectDto(), contested, $"{path}.effects[{i}]") is not { } effect)
                    continue;
                Require(!effects.Any(other => Subject(other).Equals(Subject(effect))), $"{path}.effects[{i}]", "changes what another effect of the outcome changes");
                effects.Add(effect);
            }

            return new EncounterOutcome(dto.Weight, dto.Text ?? "", effects);
        }

        // Two effects of an outcome can't be about the same thing, so that its bounds hold.
        private static (Type, string?) Subject(EncounterEffect effect) => effect switch
        {
            StandingEffect standing => (typeof(StandingEffect), standing.Faction),
            StockEffect stock => (typeof(StockEffect), stock.Item),
            FlagEffect flag => (typeof(FlagEffect), flag.Flag),
            _ => (effect.GetType(), null)
        };

        private EncounterEffect? Effect(EffectDto dto, bool contested, string path)
        {
            string[] fields;
            EncounterEffect effect;
            switch (dto.Kind)
            {
                case "days":
                    fields = ["days"];
                    Require(dto.Days is >= 1 and <= DaysEffect.Most, path, $"days must be from 1 to {DaysEffect.Most}");
                    effect = new DaysEffect(dto.Days ?? 0);
                    break;
                case "scrip":
                    fields = ["amount"];
                    Require(Within(dto.Amount, ScripEffect.Most), path, $"amount must be from {-ScripEffect.Most} to {ScripEffect.Most} and not 0");
                    effect = new ScripEffect(dto.Amount ?? 0);
                    break;
                case "standing":
                    fields = ["faction", "change"];
                    Require(contracts.Faction(dto.Faction ?? "") != null, path, $"there is no faction '{dto.Faction}'");
                    Require(Within(dto.Change, StandingEffect.Most), path, $"change must be from {-StandingEffect.Most} to {StandingEffect.Most} and not 0");
                    effect = new StandingEffect(dto.Faction ?? "", dto.Change ?? 0);
                    break;
                case "repair" or "damage":
                    fields = ["hull"];
                    Require(dto.Hull is > 0 and <= DamageEffect.Most, path, "hull must be above 0 and at most 0.5");
                    effect = dto.Kind == "repair" ? new RepairEffect(dto.Hull ?? 0) : new DamageEffect(dto.Hull ?? 0);
                    break;
                case "stock":
                    fields = ["item", "piece", "count"];
                    Require(string.IsNullOrEmpty(dto.Item) != string.IsNullOrEmpty(dto.Piece), path, "needs an item or a piece");
                    Require(dto.Count is null or >= 1 and <= StockEffect.Most, path, $"count must be from 1 to {StockEffect.Most}");
                    effect = new StockEffect(dto.Item ?? dto.Piece ?? "", dto.Item == null, dto.Count ?? 1);
                    break;
                case "offer":
                    fields = ["employer"];
                    Require(dto.Employer == null || contracts.Employer(dto.Employer) != null, path, $"there is no employer '{dto.Employer}'");
                    effect = new OfferEffect(dto.Employer);
                    break;
                case "front":
                    fields = ["for"];
                    Require(dto.For is "holder" or "attacker", path, "for must be holder or attacker");
                    Require(contested, path, "needs the condition contested: yes on the encounter or the choice");
                    effect = new FrontEffect(dto.For == "holder");
                    break;
                case "flag":
                    fields = ["set", "clear"];
                    var flag = dto.Set ?? dto.Clear;
                    Require(flag != null && (dto.Set == null || dto.Clear == null), path, "needs a flag to set or to clear");
                    Require(flag == null || known.Flags!.Contains(flag), path, $"the flag '{flag}' isn't declared");
                    effect = new FlagEffect(flag ?? "", dto.Set != null);
                    break;
                default:
                    Report(path, $"unknown effect '{dto.Kind}'");
                    return null;
            }

            foreach (var other in dto.Given().Except(fields))
                Report(path, $"{dto.Kind} has no {other}");
            return effect;
        }

        private void Plain(string? text, string path)
        {
            Require(!string.IsNullOrWhiteSpace(text), path, "is required");
            foreach (var problem in BriefingText.Problems(text ?? "", PlainPlaceholders, []))
                Report(path, problem);
        }

        private static bool Within(int? value, int most) => value is { } given && given != 0 && given >= -most && given <= most;

        private static int Words(string? text) => (text ?? "").Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length;

        private void Require(bool valid, string path, string problem)
        {
            if (!valid)
                Report(path, problem);
        }

        private void Report(string path, string problem) => lines.Report(root + path, $"{problem} (encounter '{_name}')");
    }

    private sealed class FileDto : ContentDto
    {
        public Dictionary<string, JToken>? Flags { get; set; }
        public List<JObject>? Encounters { get; set; }
    }

    private sealed class FlagDto
    {
        public string? Text { get; set; }
        public int? Days { get; set; }
    }

    private sealed class EncounterDto
    {
        public string? Id { get; set; }
        public string? Title { get; set; }
        public string? With { get; set; }
        public JToken? At { get; set; }
        public int Weight { get; set; } = 1;
        public Dictionary<string, JToken>? When { get; set; }
        public List<BriefingLineDto?>? Text { get; set; }
        public List<ChoiceDto?>? Choices { get; set; }
    }

    private sealed class ChoiceDto
    {
        public string? Text { get; set; }
        public Dictionary<string, JToken>? When { get; set; }
        public List<OutcomeDto?>? Outcomes { get; set; }
    }

    private sealed class OutcomeDto
    {
        public int Weight { get; set; } = 1;
        public string? Text { get; set; }
        public List<EffectDto?>? Effects { get; set; }
    }

    private sealed class EffectDto
    {
        public string? Kind { get; set; }
        public int? Days { get; set; }
        public int? Amount { get; set; }
        public string? Faction { get; set; }
        public int? Change { get; set; }
        public double? Hull { get; set; }
        public string? Item { get; set; }
        public string? Piece { get; set; }
        public int? Count { get; set; }
        public string? Employer { get; set; }
        public string? For { get; set; }
        public string? Set { get; set; }
        public string? Clear { get; set; }

        // The names of the fields that are given, besides the kind.
        public IEnumerable<string> Given() => new (string Name, object? Value)[]
        {
            ("days", Days), ("amount", Amount), ("faction", Faction), ("change", Change), ("hull", Hull), ("item", Item), ("piece", Piece),
            ("count", Count), ("employer", Employer), ("for", For), ("set", Set), ("clear", Clear)
        }.Where(field => field.Value != null).Select(field => field.Name);
    }
}
