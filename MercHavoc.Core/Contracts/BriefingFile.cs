using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A parsed briefing content file: JSON with a <c>schemaVersion</c> and the briefing's parts, each a list of lines
///     with a <c>text</c> and optional <c>when</c> conditions, or a text alone. Comments are allowed and unknown fields are
///     errors. Every placeholder and form (<see cref="BriefingText" />) must be known, every condition value must occur in
///     the contract content, and every part needs a fallback line (<see cref="BriefingLine.IsFallback" />).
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
                var line = dtoLines[l].ToLine(known, BriefingText.Placeholders, lineErrors);
                errors.AddRange(lineErrors.Select(e => $"part '{name}', line {l + 1}: {e}"));
                if (line != null)
                    lines.Add(line);
            }

            if (!lines.Any(l => l.IsFallback))
                errors.Add($"part '{name}' needs {BriefingLine.FallbackRule}");
            parts.Add(new BriefingPart(name, lines));
        }

        if (parts.All(p => p.Name != BriefingContent.TaskPart) && contracts.Templates.Any(t => t.Briefing.Count > 0))
            errors.Add($"there is no part '{BriefingContent.TaskPart}', which the templates' lines stand in for");

        return errors.Count > 0 ? new BriefingFile(null, errors) : new BriefingFile(new BriefingContent(parts), []);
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
        public List<BriefingLineDto>? Lines { get; set; }
    }
}
