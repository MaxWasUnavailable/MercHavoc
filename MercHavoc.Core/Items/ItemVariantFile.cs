using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Items;

/// <summary>
///     A parsed item variant content file: JSON with a <c>schemaVersion</c> and a list of <c>itemVariants</c>, each with an
///     <c>id</c>, the base <c>item</c>, a <c>name</c>, its <c>effects</c>
///     (<see cref="TraitEffectList" />), its <c>traits</c> (trait ids), its <c>jam</c> (<c>chancePercent</c> per round and
///     <c>clearSeconds</c>) and <c>heat</c> (<c>perShot</c> and <c>coolPerSecond</c>, with the limit at
///     <see cref="WeaponHeat.Limit" />), a module's <c>modifiers</c> (each a game <c>type</c> and its <c>amount</c>),
///     <c>weight</c> and <c>uniqueness</c> (<see cref="ModuleSettings" />), a weapon's <c>autoloader</c> (<c>true</c>, or its
///     <c>delay</c> and <c>rate</c>: <see cref="WeaponAutoloader" />), at least one of these, its <c>availability</c>
///     (<c>market</c> or nothing) and either a <c>price</c> or a <c>priceFactor</c>, a <c>price</c> for one with
///     <c>modifiers</c>. Comments are allowed and unknown fields are errors, so a misspelt field doesn't silently fall back
///     to a default.
/// </summary>
public sealed class ItemVariantFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    // The least heat per shot and per second, so that a weapon's heat reaches the limit and cold again.
    private const double MinHeat = 0.01;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private static readonly Dictionary<string, ModuleUniqueness> Rules =
        Enum.GetValues(typeof(ModuleUniqueness)).Cast<ModuleUniqueness>().ToDictionary(rule => rule.ToString(), rule => rule, StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyList<string> ModifierTypes = ModuleSettings.ModuleModifierTypes.Concat(TraitEffect.VehicleModifiers).ToList();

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
        var autoloader = ToAutoloader(dto.Autoloader, where, errors);
        if (dto.Effects is not { Count: > 0 } && dto.Traits is not { Count: > 0 } && dto.Jam == null && dto.Heat == null &&
            dto.Modifiers == null && dto.Weight == null && dto.Uniqueness == null && autoloader == null)
            errors.Add($"{where}: it has no effects, traits, modifiers, weight, uniqueness, jam, heat or autoloader");
        var effects = TraitEffectList.Read(dto.Effects, [TraitTarget.Weapon, TraitTarget.Module], "an item variant", where, errors);
        errors.AddRange(TraitBook.ListProblems(dto.Traits ?? [], where));
        var faults = new WeaponFaults(ToJam(dto.Jam, where, errors), ToHeat(dto.Heat, where, errors));
        var module = ToModule(dto, where, errors);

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
        else if (dto.Modifiers != null && dto.PriceFactor != null)
            errors.Add($"{where}: an item variant that sets its modifiers needs a fixed price, not a priceFactor");

        return new ItemVariant(dto.Id ?? "", dto.Item ?? "", dto.Name?.Trim() ?? "", (dto.Traits ?? []).Select(trait => trait ?? "").ToList(),
            availability.Distinct().ToList(), dto.Price, dto.PriceFactor) { Effects = effects, Faults = faults, Module = module, Autoloader = autoloader };
    }

    private static ModuleSettings ToModule(ItemVariantDto dto, string where, List<string> errors)
    {
        var modifiers = dto.Modifiers?.Select((modifier, i) => ToModifier(modifier ?? new ModifierDto(), $"{where}, modifier {i + 1}", errors)).ToList();
        if (dto.Weight is { } weight && weight is not (>= -ContentNumber.MaxAmount and <= ContentNumber.MaxAmount))
            errors.Add($"{where}: the weight must be at most {ContentNumber.MaxAmount:0} either way");
        ModuleUniqueness? uniqueness = null;
        if (dto.Uniqueness != null)
            if (Rules.TryGetValue(dto.Uniqueness, out var rule))
                uniqueness = rule;
            else
                errors.Add($"{where}: uniqueness '{dto.Uniqueness}' isn't a rule; expected none, perVehicle or perMount");
        return new ModuleSettings(modifiers, dto.Weight, uniqueness);
    }

    private static ModuleModifierSetting ToModifier(ModifierDto dto, string where, List<string> errors)
    {
        var type = ModifierTypes.FirstOrDefault(known => string.Equals(known, dto.Type, StringComparison.OrdinalIgnoreCase));
        if (dto.Type == null)
            errors.Add($"{where}: the type is missing");
        else if (type == null)
            errors.Add($"{where}: '{dto.Type}' isn't a modifier type a module variant sets; expected {string.Join(", ", ModifierTypes)}");
        else if (!ContentNumber.IsAmount(dto.Amount ?? 0))
            errors.Add($"{where}: the amount must be other than 0 and at most {ContentNumber.MaxAmount:0} either way");
        return new ModuleModifierSetting(type ?? "", dto.Amount ?? 0);
    }

    private static WeaponAutoloader? ToAutoloader(JToken? token, string where, List<string> errors)
    {
        switch (token?.Type)
        {
            case null or JTokenType.Null:
                return null;
            case JTokenType.Boolean:
                return token.Value<bool>() ? WeaponAutoloader.Plain : null;
            case JTokenType.Object:
                AutoloaderDto dto;
                try
                {
                    dto = token.ToObject<AutoloaderDto>(JsonSerializer.Create(Settings)) ?? new AutoloaderDto();
                }
                catch (JsonException e)
                {
                    errors.Add($"{where}: invalid autoloader: {e.Message}");
                    return null;
                }

                if (dto.Delay is not (null or >= 0 and <= ContentNumber.MaxAmount))
                    errors.Add($"{where}: the autoloader's delay must be at least 0 and at most {ContentNumber.MaxAmount:0}");
                if (dto.Rate is not (null or > 0 and <= ContentNumber.MaxAmount))
                    errors.Add($"{where}: the autoloader's rate must be above 0 and at most {ContentNumber.MaxAmount:0}");
                return new WeaponAutoloader(dto.Delay ?? WeaponAutoloader.GameDelay, dto.Rate);
            default:
                errors.Add($"{where}: the autoloader must be true or have a delay and a rate");
                return null;
        }
    }

    private static WeaponJam? ToJam(JamDto? dto, string where, List<string> errors)
    {
        if (dto == null)
            return null;
        if (dto.ChancePercent is not (> 0 and <= 100))
            errors.Add($"{where}: the jam's chancePercent must be above 0 and at most 100");
        if (dto.ClearSeconds is not (> 0 and <= ContentNumber.MaxAmount))
            errors.Add($"{where}: the jam's clearSeconds must be above 0 and at most {ContentNumber.MaxAmount:0}");
        return new WeaponJam(dto.ChancePercent ?? 0, dto.ClearSeconds ?? 0);
    }

    private static WeaponHeat? ToHeat(HeatDto? dto, string where, List<string> errors)
    {
        if (dto == null)
            return null;
        var least = MinHeat.ToString(CultureInfo.InvariantCulture);
        if (dto.PerShot is not (>= MinHeat and <= WeaponHeat.Limit))
            errors.Add($"{where}: the heat's perShot must be at least {least} and at most {WeaponHeat.Limit:0}");
        if (dto.CoolPerSecond is not (>= MinHeat and <= ContentNumber.MaxAmount))
            errors.Add($"{where}: the heat's coolPerSecond must be at least {least} and at most {ContentNumber.MaxAmount:0}");
        return new WeaponHeat(dto.PerShot ?? 0, dto.CoolPerSecond ?? 0);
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
        public List<TraitEffectDto?>? Effects { get; set; }
        public List<string?>? Traits { get; set; }
        public JamDto? Jam { get; set; }
        public HeatDto? Heat { get; set; }
        public List<string?>? Availability { get; set; }
        public int? Price { get; set; }
        public double? PriceFactor { get; set; }
        public List<ModifierDto?>? Modifiers { get; set; }
        public double? Weight { get; set; }
        public string? Uniqueness { get; set; }
        public JToken? Autoloader { get; set; }
    }

    private sealed class AutoloaderDto
    {
        public double? Delay { get; set; }
        public double? Rate { get; set; }
    }

    private sealed class ModifierDto
    {
        public string? Type { get; set; }
        public double? Amount { get; set; }
    }

    private sealed class JamDto
    {
        public double? ChancePercent { get; set; }
        public double? ClearSeconds { get; set; }
    }

    private sealed class HeatDto
    {
        public double? PerShot { get; set; }
        public double? CoolPerSecond { get; set; }
    }
}
