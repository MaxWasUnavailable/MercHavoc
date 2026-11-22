using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A parsed briefing content file: JSON with a <c>schemaVersion</c> and the briefing's parts, each a list of lines
///     with a <c>text</c> and optional <c>when</c> conditions. Comments are allowed and unknown fields are errors. Every
///     placeholder and form (<see cref="BriefingText" />) must be known, every condition value must occur in the contract content, and every part needs a
///     fallback line: one without conditions or optional placeholders, so it fits any contract.
/// </summary>
public sealed class BriefingFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private BriefingFile(BriefingContent? content, IReadOnlyList<string> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>The content, or null if the file has problems.</summary>
    public BriefingContent? Content { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses a briefing content file whose conditions refer to <paramref name="contracts" />. Problems are reported
    ///     in <see cref="Errors" />, never thrown.
    /// </summary>
    public static BriefingFile Parse(string json, ContractContent contracts)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid briefing file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid briefing file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported briefing file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Parts == null || file.Parts.Count == 0)
            return Failed("there are no parts");

        var known = BriefingCondition.Known(contracts);
        var errors = new List<string>();
        var parts = new List<BriefingPart>();
        for (var p = 0; p < file.Parts.Count; p++)
        {
            var dto = file.Parts[p];
            var name = string.IsNullOrEmpty(dto.Name) ? $"{p + 1}" : dto.Name;
            var lines = new List<BriefingLine>();
            var dtoLines = dto.Lines ?? [];
            for (var l = 0; l < dtoLines.Count; l++)
            {
                var lineErrors = new List<string>();
                var line = ToLine(dtoLines[l], known, lineErrors);
                errors.AddRange(lineErrors.Select(e => $"part '{name}', line {l + 1}: {e}"));
                if (line != null)
                    lines.Add(line);
            }

            if (!lines.Any(IsFallback))
                errors.Add($"part '{name}' needs a fallback line: one without conditions and without " +
                           string.Join(" or ", BriefingText.Optional.Select(o => $"{{{o}}}")));
            parts.Add(new BriefingPart(name, lines));
        }

        return errors.Count > 0 ? new BriefingFile(null, errors) : new BriefingFile(new BriefingContent(parts), []);
    }

    private static bool IsFallback(BriefingLine line) =>
        line.When.Count == 0 && !BriefingText.Names(line.Text)!.Intersect(BriefingText.Optional).Any();

    private static BriefingLine? ToLine(LineDto dto, IReadOnlyDictionary<string, HashSet<string>> known, List<string> errors)
    {
        if (dto.Text == null)
            errors.Add("text is required");
        else if (BriefingText.Names(dto.Text) is not { } names)
            errors.Add("a brace isn't matched; braces only enclose placeholders");
        else
            errors.AddRange(names.Where(n => !BriefingText.IsKnown(n)).Distinct().Select(n => n.Contains(':')
                ? $"{{{n}}} isn't a form: write {{employer:singular|plural}} or {{target:singular|plural}}"
                : $"unknown placeholder {{{n}}}"));

        var values = new Dictionary<string, IReadOnlyList<string>>();
        IntRange? difficulty = null;
        foreach (var condition in dto.When ?? [])
        {
            if (condition.Key == BriefingCondition.DifficultyKey)
                difficulty = Difficulty(condition.Value, errors);
            else if (!known.TryGetValue(condition.Key, out var allowed))
                errors.Add($"unknown condition '{condition.Key}'");
            else if (Strings(condition.Value) is not { } list)
                errors.Add($"condition '{condition.Key}' must be a text or a list of texts");
            else
            {
                errors.AddRange(list.Where(v => !allowed.Contains(v)).Select(v => $"condition '{condition.Key}': no contract has '{v}'"));
                values[condition.Key] = list;
            }
        }

        return errors.Count > 0 ? null : new BriefingLine(new BriefingCondition(values, difficulty), dto.Text!);
    }

    private static IReadOnlyList<string>? Strings(JToken token) => token.Type switch
    {
        JTokenType.String => [token.Value<string>()!],
        JTokenType.Array when token.Children().All(t => t.Type == JTokenType.String) && token.HasValues =>
            token.Values<string>().Select(s => s!).ToList(),
        _ => null
    };

    private static IntRange? Difficulty(JToken token, List<string> errors)
    {
        if (token is JObject range && range.Properties().All(p => p.Name is "min" or "max" && p.Value.Type == JTokenType.Integer))
        {
            var result = new IntRange(range.Value<int?>("min") ?? 1, range.Value<int?>("max") ?? 10);
            if (result.Min >= 1 && result.Max <= 10 && result.Min <= result.Max)
                return result;
        }

        errors.Add("condition 'difficulty' must be { \"min\": n, \"max\": n } within 1 to 10, either one optional");
        return null;
    }

    private static BriefingFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<PartDto>? Parts { get; set; }
    }

    private sealed class PartDto
    {
        public string Name { get; set; } = "";
        public List<LineDto>? Lines { get; set; }
    }

    private sealed class LineDto
    {
        public string? Text { get; set; }
        public Dictionary<string, JToken>? When { get; set; }
    }
}
