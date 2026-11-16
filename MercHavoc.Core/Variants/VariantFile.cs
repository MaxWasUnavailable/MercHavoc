using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Core.Variants;

/// <summary>
///     A parsed variant content file: JSON with a <c>schemaVersion</c>, the <c>chassis</c> its variants are built on and
///     a list of <c>variants</c>, each with an <c>id</c>, a <c>designation</c>, an optional <c>nickname</c>, its
///     <c>availability</c> (<c>market</c>, <c>scenarios</c>), an optional fixed <c>price</c> and its loadout
///     (<c>weapons</c>, <c>modules</c>, <c>supports</c>). Comments are allowed and unknown fields are errors, so a
///     misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class VariantFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private static readonly Dictionary<string, VariantAvailability> Places =
        Enum.GetValues(typeof(VariantAvailability)).Cast<VariantAvailability>().ToDictionary(p => p.ToString(), p => p, StringComparer.OrdinalIgnoreCase);

    private VariantFile(IReadOnlyList<Variant> variants, IReadOnlyList<string> errors)
    {
        Variants = variants;
        Errors = errors;
    }

    /// <summary>The well-formed variants, in file order.</summary>
    public IReadOnlyList<Variant> Variants { get; }

    /// <summary>Problems found in the file, each naming <c>source</c>; a variant with problems is left out of <see cref="Variants" />.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses the variant file named <paramref name="source" />. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static VariantFile Parse(string json, string source)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"{source}: invalid variant file: {e.Message}");
        }

        if (file == null)
            return Failed($"{source}: invalid variant file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"{source}: unsupported variant file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (string.IsNullOrWhiteSpace(file.Chassis))
            return Failed($"{source}: the chassis is missing");

        var errors = new List<string>();
        var variants = new List<Variant>();
        foreach (var (dto, index) in (file.Variants ?? []).Select((dto, index) => (dto, index)))
        {
            var variantErrors = new List<string>();
            var variant = ToVariant(dto ?? new VariantDto(), file.Chassis!, $"{source}, variant", index, variantErrors);
            if (variants.Any(v => v.Id == variant.Id))
                variantErrors.Add($"{source}, variant '{variant.Id}': the id is used more than once");

            errors.AddRange(variantErrors);
            if (variantErrors.Count == 0)
                variants.Add(variant);
        }

        if (variants.Count == 0 && errors.Count == 0)
            errors.Add($"{source}: the file has no variants");
        return new VariantFile(variants, errors);
    }

    private static VariantFile Failed(string error) => new([], [error]);

    private static Variant ToVariant(VariantDto dto, string chassis, string prefix, int index, List<string> errors)
    {
        var id = dto.Id ?? "";
        var where = $"{prefix} '{(id == "" ? $"#{index + 1}" : id)}'";
        if (!ContentId.IsValid(id))
            errors.Add($"{where}: {ContentId.Rule}");
        if (string.IsNullOrWhiteSpace(dto.Designation))
            errors.Add($"{where}: the designation is missing");
        if (dto.Nickname != null && string.IsNullOrWhiteSpace(dto.Nickname))
            errors.Add($"{where}: the nickname is blank; leave it out instead");
        if (dto.Price < 0)
            errors.Add($"{where}: the price can't be negative");

        if (dto.Availability == null || dto.Availability.Count == 0)
            errors.Add($"{where}: the availability is missing; list market, scenarios or both");
        var availability = new List<VariantAvailability>();
        foreach (var place in dto.Availability ?? [])
            if (place != null && Places.TryGetValue(place, out var parsed))
                availability.Add(parsed);
            else
                errors.Add($"{where}: availability '{place}' isn't a place; expected market or scenarios");

        var loadout = LoadoutJson.ToLoadout(dto.Weapons, dto.Modules, dto.Supports, where, errors);
        return new Variant(id, dto.Designation ?? "", dto.Nickname, chassis, loadout, availability.Distinct().ToList(), dto.Price);
    }

    // The file's JSON shape. Field names match case-insensitively; an omitted list is empty.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public string? Chassis { get; set; }
        public List<VariantDto?>? Variants { get; set; }
    }

    private sealed class VariantDto
    {
        public string? Id { get; set; }
        public string? Designation { get; set; }
        public string? Nickname { get; set; }
        public List<string>? Availability { get; set; }
        public int? Price { get; set; }
        public List<LoadoutJson.WeaponDto?>? Weapons { get; set; }
        public List<LoadoutJson.ModuleDto?>? Modules { get; set; }
        public List<LoadoutJson.SupportDto?>? Supports { get; set; }
    }
}
