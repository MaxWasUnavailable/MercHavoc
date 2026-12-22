using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A parsed briefing content file: JSON with a <c>schemaVersion</c> and the general briefing <c>lines</c>, each a
///     <c>text</c> with optional <c>when</c> conditions, or a text alone. Comments are allowed and unknown fields are errors.
///     Every placeholder and form (<see cref="BriefingText" />) must be known, every condition value must occur in the
///     contract content, and one line must be a fallback (<see cref="BriefingLine.IsFallback" />).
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

        var known = BriefingCondition.Known(contracts);
        var errors = new List<string>();
        var lines = new List<BriefingLine>();
        var dtos = file.Lines ?? [];
        for (var l = 0; l < dtos.Count; l++)
        {
            var lineErrors = new List<string>();
            if (dtos[l].ToLine(known, BriefingText.Placeholders, lineErrors) is { } line)
                lines.Add(line);
            errors.AddRange(lineErrors.Select(e => $"line {l + 1}: {e}"));
        }

        if (errors.Count == 0 && !lines.Any(l => l.IsFallback))
            errors.Add($"the file needs {BriefingLine.FallbackRule}");

        return errors.Count > 0 ? new BriefingFile(null, errors) : new BriefingFile(new BriefingContent(lines), []);
    }

    private static BriefingFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<BriefingLineDto>? Lines { get; set; }
    }
}
