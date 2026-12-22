using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Bases;

/// <summary>
///     A parsed base content file: JSON with a <c>schemaVersion</c> and the <c>sections</c>, each with an <c>id</c> of
///     <see cref="BaseCatalog.SectionIds" />, a <c>label</c>, its entries as <c>levels</c> or <c>modules</c>, the id of the
///     entry a new outfit has as <c>start</c> (none if left out), and the <c>repairPrice</c> and <c>repairDays</c> of the
///     section while it is damaged (0 if left out). An entry has an <c>id</c>, a <c>label</c>, its <c>price</c>,
///     <c>installDays</c> and <c>upkeep</c> (0 if left out), its <c>effects</c>, each with a <c>kind</c> of
///     <see cref="BaseEffect.Kinds" /> and that kind's fields, and a <c>picture</c> (its id if left out). The starts must give a
///     squad and a berth. Comments are allowed and unknown fields are errors.
/// </summary>
public sealed class BaseFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializer Serializer = ContractFile.TemplateSerializer;

    private BaseFile(BaseCatalog? catalog, IReadOnlyList<string> errors)
    {
        Catalog = catalog;
        Errors = errors;
    }

    /// <summary>The sections, or null if the file has problems.</summary>
    public BaseCatalog? Catalog { get; }

    /// <summary>Problems found in the file, each with the section and entry it is in.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a base file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static BaseFile Parse(string json)
    {
        FileDto file;
        try
        {
            file = JObject.Parse(json).ToObject<FileDto>(Serializer)!;
        }
        catch (JsonException e)
        {
            return Failed($"Invalid base file: {ContractFile.OneLine(e)}");
        }

        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported base file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var problems = new Problems([], "");
        var sections = ReadAll<SectionDto, BaseSection>(file.Sections, "section", problems, ToSection);
        if (problems.None)
        {
            var start = sections.SelectMany(section => section.Start?.Effects ?? []).ToList();
            if (!start.OfType<SquadEffect>().Any())
                problems.Add("the start gives no squad");
            if (!start.OfType<BerthsEffect>().Any())
                problems.Add("the start gives no berth");
        }

        return problems.None ? new BaseFile(new BaseCatalog(sections), []) : new BaseFile(null, problems.All);
    }

    private static BaseSection ToSection(SectionDto dto, Problems problems)
    {
        if (!BaseCatalog.SectionIds.Contains(dto.Id))
            problems.Add($"there is no such section; expected one of {string.Join(", ", BaseCatalog.SectionIds)}");
        if (string.IsNullOrWhiteSpace(dto.Label))
            problems.Add("has no label");
        if (dto.Levels != null == (dto.Modules != null))
            problems.Add("needs either levels or modules");
        RefuseNegative(problems, ("repairPrice", dto.RepairPrice), ("repairDays", dto.RepairDays));

        var kind = dto.Levels != null ? BaseSectionKind.Levels : BaseSectionKind.Modules;
        var tokens = dto.Levels ?? dto.Modules ?? [];
        var entries = ReadAll<EntryDto, BaseEntry>(tokens, "entry", problems, ToEntry);
        var start = entries.FirstOrDefault(entry => entry.Id == dto.Start);
        if (dto.Start != null && tokens.All(token => Field(token, "id")?.ToString() != dto.Start))
            problems.Add($"start: there is no entry '{dto.Start}'");
        return new BaseSection(dto.Id ?? "", dto.Label ?? "", kind, start, entries, dto.RepairPrice, dto.RepairDays);
    }

    private static BaseEntry ToEntry(EntryDto dto, Problems problems)
    {
        if (!ContentId.IsValid(dto.Id ?? ""))
            problems.Add(ContentId.Rule);
        if (string.IsNullOrWhiteSpace(dto.Label))
            problems.Add("has no label");
        RefuseNegative(problems, ("price", dto.Price), ("installDays", dto.InstallDays), ("upkeep", dto.Upkeep));

        var effects = (dto.Effects ?? []).Select((effect, index) => ToEffect(effect, problems.In($"effect {index + 1}"))).OfType<BaseEffect>().ToList();
        return new BaseEntry(dto.Id ?? "", dto.Label ?? "", dto.Price, dto.InstallDays, dto.Upkeep, effects, dto.Picture ?? dto.Id ?? "");
    }

    private static void RefuseNegative(Problems problems, params (string Name, int Value)[] fields)
    {
        foreach (var (name, value) in fields)
            if (value < 0)
                problems.Add($"{name} can't be negative");
    }

    private static BaseEffect? ToEffect(JToken token, Problems problems)
    {
        var kind = Field(token, "kind")?.ToString() ?? "";
        if (!BaseEffect.Kinds.TryGetValue(kind, out var type))
        {
            problems.Add($"there is no kind '{kind}'; expected one of {string.Join(", ", BaseEffect.Kinds.Keys)}");
            return null;
        }

        var fields = (JObject)token.DeepClone();
        fields.Property("kind", StringComparison.OrdinalIgnoreCase)!.Remove();
        if (Read(fields, type, problems) is not BaseEffect effect)
            return null;
        foreach (var problem in effect.Problems())
            problems.Add(problem);
        return effect;
    }

    // Reads each of tokens and converts it, its problems under its id, or its number while it has none. An id counts once.
    private static List<T> ReadAll<TDto, T>(JArray? tokens, string what, Problems problems, Func<TDto, Problems, T> convert) where TDto : class
    {
        var ids = new HashSet<string>();
        var read = new List<T>();
        foreach (var (token, index) in (tokens ?? []).Select((token, index) => (token, index)))
        {
            var id = Field(token, "id")?.ToString();
            var own = problems.In(string.IsNullOrEmpty(id) ? $"{what} {index + 1}" : $"{what} '{id}'");
            if (!string.IsNullOrEmpty(id) && !ids.Add(id!))
                own.Add("its id is used twice");
            if (Read(token, typeof(TDto), own) is TDto dto)
                read.Add(convert(dto, own));
        }

        return read;
    }

    private static JToken? Field(JToken token, string name) => (token as JObject)?.GetValue(name, StringComparison.OrdinalIgnoreCase);

    private static object? Read(JToken token, Type type, Problems problems)
    {
        try
        {
            return token is JObject ? token.ToObject(type, Serializer) : throw new JsonSerializationException("must be an object");
        }
        catch (JsonException e)
        {
            problems.Add(ContractFile.OneLine(e));
            return null;
        }
    }

    private static BaseFile Failed(string error) => new(null, [error]);

    // The problems found in the file, and the place the next ones are in.
    private sealed class Problems(List<string> all, string place)
    {
        public IReadOnlyList<string> All => all;
        public bool None => all.Count == 0;
        public void Add(string problem) => all.Add(place == "" ? problem : $"{place}: {problem}");
        public Problems In(string part) => new(all, place == "" ? part : $"{place}, {part}");
    }

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public JArray? Sections { get; set; }
    }

    private sealed class SectionDto
    {
        public string? Id { get; set; }
        public string? Label { get; set; }
        public string? Start { get; set; }
        public int RepairPrice { get; set; }
        public int RepairDays { get; set; }
        public JArray? Levels { get; set; }
        public JArray? Modules { get; set; }
    }

    private sealed class EntryDto
    {
        public string? Id { get; set; }
        public string? Label { get; set; }
        public int Price { get; set; }
        public int InstallDays { get; set; }
        public int Upkeep { get; set; }
        public JArray? Effects { get; set; }
        public string? Picture { get; set; }
    }
}
