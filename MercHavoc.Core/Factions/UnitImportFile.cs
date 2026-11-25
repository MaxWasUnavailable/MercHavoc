using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Factions;

/// <summary>A unit that stands in one map's scene only, which forces field on every map as <c>import:&lt;id&gt;</c>.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Scene">The scene it stands in.</param>
/// <param name="Unit">The name of its object there.</param>
public sealed record UnitImport(string Id, string Scene, string Unit);

/// <summary>
///     The parsed unit import file: JSON with a <c>schemaVersion</c> and <c>imports</c>, each an <c>id</c>, a <c>scene</c> and
///     a <c>unit</c>. Comments are allowed and unknown fields are errors. An entry with a problem is left out.
/// </summary>
public sealed class UnitImportFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private UnitImportFile(IReadOnlyList<UnitImport> imports, IReadOnlyList<string> errors)
    {
        Imports = imports;
        Errors = errors;
    }

    /// <summary>The imports without problems; empty if the file couldn't be read.</summary>
    public IReadOnlyList<UnitImport> Imports { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a unit import file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static UnitImportFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return new UnitImportFile([], [$"Invalid unit import file: {e.Message}"]);
        }

        if (file == null)
            return new UnitImportFile([], ["Invalid unit import file: it is empty"]);
        if (file.SchemaVersion != CurrentSchemaVersion)
            return new UnitImportFile([], [$"Unsupported unit import file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}"]);

        var imports = new List<UnitImport>();
        var errors = new List<string>();
        foreach (var dto in file.Imports ?? [])
        {
            var problem = dto == null ? "an import is empty"
                : !ContentId.IsValid(dto.Id) ? $"import '{dto.Id}': {ContentId.Rule}"
                : imports.Any(i => i.Id == dto.Id) ? $"import id '{dto.Id}' is used twice"
                : string.IsNullOrWhiteSpace(dto.Scene) ? $"import '{dto.Id}': the scene is missing"
                : string.IsNullOrWhiteSpace(dto.Unit) ? $"import '{dto.Id}': the unit is missing"
                : null;
            if (problem == null)
                imports.Add(new UnitImport(dto!.Id, dto.Scene!, dto.Unit!));
            else
                errors.Add(problem);
        }

        return new UnitImportFile(imports, errors);
    }

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<ImportDto?>? Imports { get; set; }
    }

    private sealed class ImportDto
    {
        public string Id { get; set; } = "";
        public string? Scene { get; set; }
        public string? Unit { get; set; }
    }
}
