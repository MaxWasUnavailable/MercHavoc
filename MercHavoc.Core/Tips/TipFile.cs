using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Contracts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Tips;

/// <summary>
///     A parsed file of loading tips: JSON with a <c>schemaVersion</c> and the <c>tips</c>, each a text alone or an object
///     with its <c>text</c>, or the asset name of one of the game's tips as <c>game</c>, and optionally <c>when</c> (the
///     conditions of briefing lines) and <c>weight</c>. Comments are allowed and unknown fields are errors. A tip with a
///     problem leaves out only itself.
/// </summary>
public sealed class TipFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });

    private TipFile(IReadOnlyList<LoadingTip> tips, IReadOnlyList<string> errors)
    {
        Tips = tips;
        Errors = errors;
    }

    /// <summary>The tips without problems; none if the file as a whole can't be read.</summary>
    public IReadOnlyList<LoadingTip> Tips { get; }

    /// <summary>Problems found in the file, a tip's with its line.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses a tip file whose conditions refer to <paramref name="contracts" /> and whose placeholders are filled from
    ///     <paramref name="numbers" />. Problems are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static TipFile Parse(string json, ContractContent contracts, IReadOnlyDictionary<string, string?> numbers)
    {
        FileDto file;
        try
        {
            using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
            file = JObject.Load(reader).ToObject<FileDto>(Serializer)!;
        }
        catch (JsonException e)
        {
            return Failed($"Invalid tip file: {ContractFile.OneLine(e)}");
        }

        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported tip file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Tips is not { Count: > 0 })
            return Failed("there are no tips");

        var known = BriefingCondition.Known(contracts);
        var errors = new List<string>();
        var tips = new List<LoadingTip>();
        foreach (var entry in file.Tips)
        {
            var problems = new List<string>();
            if (ToTip(entry, known, numbers, problems) is { } tip)
                tips.Add(tip);
            errors.AddRange(problems.Select(p => $"line {((IJsonLineInfo)entry).LineNumber}: {p}"));
        }

        return new TipFile(tips, errors);
    }

    private static LoadingTip? ToTip(JToken entry, IReadOnlyDictionary<string, HashSet<string>?> known, IReadOnlyDictionary<string, string?> numbers,
        List<string> problems)
    {
        TipDto dto;
        try
        {
            dto = entry.Type switch
            {
                JTokenType.String => new TipDto { Text = entry.Value<string>() },
                JTokenType.Object => entry.ToObject<TipDto>(Serializer)!,
                _ => throw new JsonSerializationException("a tip must be a text or an object")
            };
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

        if (string.IsNullOrWhiteSpace(dto.Text) == string.IsNullOrWhiteSpace(dto.Game))
            problems.Add("a tip needs either text or game");
        if (dto.Weight < 1)
            problems.Add("weight must be at least 1");
        var when = BriefingLineDto.Condition(dto.When, known, problems);

        if (dto.Text is { } text)
            problems.AddRange(BriefingText.Names(text) is { } names
                ? names.Where(name => !numbers.ContainsKey(name)).Select(name => $"unknown placeholder {{{name}}}")
                : ["a brace isn't matched; braces only enclose placeholders"]);

        return problems.Count > 0 ? null : new LoadingTip(dto.Text == null ? null : BriefingText.Fill(dto.Text, numbers), dto.Game, when, dto.Weight);
    }

    private static TipFile Failed(string error) => new([], [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public JArray? Tips { get; set; }
    }

    private sealed class TipDto
    {
        public string? Text { get; set; }
        public string? Game { get; set; }
        public Dictionary<string, JToken>? When { get; set; }
        public int Weight { get; set; } = 1;
    }
}
