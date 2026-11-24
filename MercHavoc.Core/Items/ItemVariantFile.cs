using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using Newtonsoft.Json;

namespace MercHavoc.Core.Items;

/// <summary>
///     A parsed item variant content file: JSON with a <c>schemaVersion</c> and a list of <c>itemVariants</c>, each with an
///     <c>id</c>, the base <c>item</c>, a <c>name</c>, its <c>traits</c> (trait ids), its <c>availability</c>
///     (<c>market</c> or nothing) and either a <c>price</c> or a <c>priceFactor</c>. Comments are allowed and unknown fields
///     are errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class ItemVariantFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private static readonly Dictionary<string, ItemVariantAvailability> Places =
        Enum.GetValues(typeof(ItemVariantAvailability)).Cast<ItemVariantAvailability>().ToDictionary(p => p.ToString(), p => p, StringComparer.OrdinalIgnoreCase);

    private ItemVariantFile(IReadOnlyList<ItemVariant> itemVariants, IReadOnlyList<string> errors)
    {
        ItemVariants = itemVariants;
        Errors = errors;
    }

    /// <summary>The well-formed item variants, in file order.</summary>
    public IReadOnlyList<ItemVariant> ItemVariants { get; }

    /// <summary>Problems found in the file, each naming <c>source</c>; an item variant with problems is left out of <see cref="ItemVariants" />.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses the item variant file named <paramref name="source" />. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static ItemVariantFile Parse(string json, string source)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"{source}: invalid item variant file: {e.Message}");
        }

        if (file == null)
            return Failed($"{source}: invalid item variant file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"{source}: unsupported item variant file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var itemVariants = new List<ItemVariant>();
        foreach (var (dto, index) in (file.ItemVariants ?? []).Select((dto, index) => (dto ?? new ItemVariantDto(), index)))
        {
            var count = errors.Count;
            var itemVariant = ToItemVariant(dto, Where(source, dto.Id, index), errors);
            if (errors.Count == count)
                itemVariants.Add(itemVariant);
        }

        return new ItemVariantFile(itemVariants, errors);
    }

    /// <summary>How problems name an item variant of the file <paramref name="source" />: by its id, or its place in the file without one.</summary>
    internal static string Where(string source, string? id, int index = 0) => $"{source}, item variant '{(string.IsNullOrEmpty(id) ? $"#{index + 1}" : id)}'";

    private static ItemVariantFile Failed(string error) => new([], [error]);

    private static ItemVariant ToItemVariant(ItemVariantDto dto, string where, List<string> errors)
    {
        if (!ContentId.IsValid(dto.Id ?? ""))
            errors.Add($"{where}: {ContentId.Rule}");
        if (string.IsNullOrWhiteSpace(dto.Item))
            errors.Add($"{where}: the item is missing");
        else if (ItemKey.IsKey(dto.Item))
            errors.Add($"{where}: '{dto.Item}' is an item variant; the base must be a stock item");
        if (string.IsNullOrWhiteSpace(dto.Name))
            errors.Add($"{where}: the name is missing");
        if (dto.Traits == null || dto.Traits.Count == 0)
            errors.Add($"{where}: it has no traits");
        errors.AddRange(TraitBook.ListProblems(dto.Traits ?? [], where));

        if (dto.Availability == null)
            errors.Add($"{where}: the availability is missing; list market or nothing");
        var availability = new List<ItemVariantAvailability>();
        foreach (var place in dto.Availability ?? [])
            if (place != null && Places.TryGetValue(place, out var parsed))
                availability.Add(parsed);
            else
                errors.Add($"{where}: availability '{place}' isn't a place; expected market");

        if (dto.Price == null == (dto.PriceFactor == null) || dto.Price <= 0 || dto.PriceFactor is { } factor && !ContentNumber.IsFactor(factor))
            errors.Add($"{where}: it needs either a price above 0 or a priceFactor above 0, at most {ContentNumber.MaxFactor:0}");

        return new ItemVariant(dto.Id ?? "", dto.Item ?? "", dto.Name?.Trim() ?? "", (dto.Traits ?? []).Select(trait => trait ?? "").ToList(),
            availability.Distinct().ToList(), dto.Price, dto.PriceFactor);
    }

    // The file's JSON shape. Field names match case-insensitively; an omitted list is empty.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<ItemVariantDto?>? ItemVariants { get; set; }
    }

    private sealed class ItemVariantDto
    {
        public string? Id { get; set; }
        public string? Item { get; set; }
        public string? Name { get; set; }
        public List<string?>? Traits { get; set; }
        public List<string?>? Availability { get; set; }
        public int? Price { get; set; }
        public double? PriceFactor { get; set; }
    }
}
