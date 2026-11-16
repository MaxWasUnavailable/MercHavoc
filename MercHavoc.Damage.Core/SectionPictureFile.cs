using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Damage.Core;

/// <summary>
///     A parsed section picture content file: JSON with a <c>schemaVersion</c> and a list of <c>chassis</c>, each with a
///     mask for its <c>tile</c> icon and its <c>drawing</c>: the picture's <c>size</c> in pixels and per section the
///     rectangles it covers, as <c>[left, top, right, bottom]</c> fractions of the picture. Comments are allowed and
///     unknown fields are errors.
/// </summary>
public sealed class SectionPictureFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private SectionPictureFile(SectionPictureMap map, IReadOnlyList<string> errors)
    {
        Map = map;
        Errors = errors;
    }

    /// <summary>The well-formed chassis.</summary>
    public SectionPictureMap Map { get; }

    /// <summary>Problems found in the file; a chassis with problems is left out of <see cref="Map" />.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a section picture file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static SectionPictureFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid section picture file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid section picture file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported section picture file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var byChassis = new Dictionary<string, IReadOnlyDictionary<PictureKind, PictureMask>>();
        foreach (var (dto, index) in (file.Chassis ?? []).Select((dto, index) => (dto ?? new ChassisDto(), index)))
        {
            var chassis = dto.Chassis ?? "";
            var where = chassis == "" ? $"Chassis #{index + 1}" : $"Chassis '{chassis}'";
            var chassisErrors = new List<string>();
            if (chassis == "")
                chassisErrors.Add($"{where}: the chassis is missing");
            else if (byChassis.ContainsKey(chassis))
                chassisErrors.Add($"{where}: the chassis is listed more than once");

            var pictures = new Dictionary<PictureKind, PictureMask>();
            foreach (var (kind, picture) in new[] { (PictureKind.Tile, dto.Tile), (PictureKind.Drawing, dto.Drawing) })
                if (picture != null)
                    pictures[kind] = ToMask(picture, $"{where}, {kind.ToString().ToLowerInvariant()} picture", chassisErrors);
            if (pictures.Count == 0)
                chassisErrors.Add($"{where}: there are no pictures; give a tile or a drawing");

            errors.AddRange(chassisErrors);
            if (chassisErrors.Count == 0)
                byChassis[chassis] = pictures;
        }

        return new SectionPictureFile(new SectionPictureMap(byChassis), errors);
    }

    private static SectionPictureFile Failed(string error) => new(SectionPictureMap.Empty, [error]);

    private static PictureMask ToMask(PictureDto dto, string where, List<string> errors)
    {
        var size = dto.Size ?? [];
        if (size.Length != 2 || size.Any(s => s <= 0))
            errors.Add($"{where}: the size must be the picture's width and height in pixels, both above 0");
        if (dto.Sections == null)
            errors.Add($"{where}: the sections are missing; give {{}} for a chassis without sections");

        var sections = new List<SectionArea>();
        foreach (var pair in dto.Sections ?? [])
        {
            var name = pair.Key;
            if (string.IsNullOrWhiteSpace(name))
                errors.Add($"{where}: a section's name is missing");
            var areas = (pair.Value ?? []).Select(a => a is { Length: 4 } ? new MaskRect(a[0], a[1], a[2], a[3]) : default).ToList();
            if (areas.Count == 0)
                errors.Add($"{where}, section '{name}': it has no areas");
            if (areas.Any(a => !a.IsValid))
                errors.Add($"{where}, section '{name}': each area must be [left, top, right, bottom], between 0 and 1, left before right and top before bottom");
            foreach (var other in sections.Where(other => other.Areas.Any(a => areas.Any(a.Overlaps))))
                errors.Add($"{where}: sections '{other.Section}' and '{name}' overlap");
            sections.Add(new SectionArea(name, areas));
        }

        return new PictureMask(size.ElementAtOrDefault(0), size.ElementAtOrDefault(1), sections);
    }

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<ChassisDto?>? Chassis { get; set; }
    }

    private sealed class ChassisDto
    {
        public string? Chassis { get; set; }
        public PictureDto? Tile { get; set; }
        public PictureDto? Drawing { get; set; }
    }

    private sealed class PictureDto
    {
        public int[]? Size { get; set; }
        public Dictionary<string, List<double[]?>?>? Sections { get; set; }
    }
}
