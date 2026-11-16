using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Damage.Core;

/// <summary>
///     A parsed section map content file: JSON with a <c>schemaVersion</c>, an optional <c>passThrough</c> for sections
///     with their own hitbox (<see cref="SectionDefinition.DefaultPassThrough" /> if left out), and a list of
///     <c>chassis</c>, each with its <c>sections</c> (name, root transform path, structure and armor shares, for a
///     section inside the hull outline its <c>hullShare</c>, otherwise optionally its own <c>passThrough</c>). Comments
///     are allowed and unknown fields are errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class SectionMapFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private SectionMapFile(SectionMap map, IReadOnlyList<string> errors)
    {
        Map = map;
        Errors = errors;
    }

    /// <summary>The well-formed chassis.</summary>
    public SectionMap Map { get; }

    /// <summary>Problems found in the file; a chassis with problems is left out of <see cref="Map" />.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a section map file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static SectionMapFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid section map file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid section map file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported section map file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        var passThrough = file.PassThrough ?? SectionDefinition.DefaultPassThrough;
        if (!IsPassThrough(passThrough))
            return Failed($"The pass-through share {passThrough} must be at least 0 and below 1");

        var errors = new List<string>();
        var byChassis = new Dictionary<string, IReadOnlyList<SectionDefinition>>();
        foreach (var (dto, index) in (file.Chassis ?? []).Select((dto, index) => (dto ?? new ChassisDto(), index)))
        {
            var chassis = dto.Chassis ?? "";
            var where = chassis == "" ? $"Chassis #{index + 1}" : $"Chassis '{chassis}'";
            var chassisErrors = new List<string>();
            if (chassis == "")
                chassisErrors.Add($"{where}: the chassis is missing");
            else if (byChassis.ContainsKey(chassis))
                chassisErrors.Add($"{where}: the chassis is listed more than once");
            if (dto.Sections == null || dto.Sections.Count == 0)
                chassisErrors.Add($"{where}: there are no sections");

            var sections = (dto.Sections ?? []).Select((section, i) => ToSection(section ?? new SectionDto(), where, i, passThrough, chassisErrors)).ToList();
            foreach (var name in sections.GroupBy(s => s.Name).Where(g => g.Key != "" && g.Count() > 1))
                chassisErrors.Add($"{where}: section '{name.Key}' is listed more than once");
            if (sections.Sum(s => s.HullShare) > 1)
                chassisErrors.Add($"{where}: the sections' hull shares add up to more than 1; they must be at most 1 together");

            errors.AddRange(chassisErrors);
            if (chassisErrors.Count == 0)
                byChassis[chassis] = sections;
        }

        return new SectionMapFile(new SectionMap(byChassis, passThrough), errors);
    }

    private static SectionMapFile Failed(string error) => new(SectionMap.Empty, [error]);

    private static SectionDefinition ToSection(SectionDto dto, string chassisWhere, int index, double passThrough, List<string> errors)
    {
        var named = !string.IsNullOrWhiteSpace(dto.Name);
        var where = named ? $"{chassisWhere}, section '{dto.Name}'" : $"{chassisWhere}, section #{index + 1}";
        if (!named)
            errors.Add($"{where}: the name is missing");
        if (string.IsNullOrWhiteSpace(dto.Root))
            errors.Add($"{where}: the root transform path is missing");
        if (dto.Structure is not (> 0 and <= 1) || dto.Armor is not (>= 0 and <= 1))
            errors.Add($"{where}: the structure share must be above 0 and the armor share at least 0, both at most 1");
        if (dto.HullShare is not (>= 0 and <= 1))
            errors.Add($"{where}: the hull share must be above 0 and at most 1, or left out for a section with its own hitbox");
        if (dto.PassThrough is { } own && (dto.HullShare > 0 || !IsPassThrough(own)))
            errors.Add($"{where}: the pass-through share must be at least 0 and below 1, and only a section with its own hitbox (no hull share) has one");
        return new SectionDefinition(dto.Name ?? "", dto.Root ?? "", dto.Structure, dto.Armor, dto.HullShare, dto.PassThrough ?? passThrough);
    }

    private static bool IsPassThrough(double share) => share is >= 0 and < 1;

    // The file's JSON shape. Field names match case-insensitively; the mapping above reports omitted required fields.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public double? PassThrough { get; set; }
        public List<ChassisDto?>? Chassis { get; set; }
    }

    private sealed class ChassisDto
    {
        public string? Chassis { get; set; }
        public List<SectionDto?>? Sections { get; set; }
    }

    private sealed class SectionDto
    {
        public string? Name { get; set; }
        public string? Root { get; set; }
        public double Structure { get; set; }
        public double Armor { get; set; } = -1;
        public double HullShare { get; set; }
        public double? PassThrough { get; set; }
    }
}
