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
///     <c>availability</c> (<c>market</c>, <c>scenarios</c>), an optional fixed <c>price</c>, its loadout
///     (<c>weapons</c>, <c>modules</c>, each entry optionally <c>locked</c>) and optional
///     <c>mounts</c> changes (<c>weapons</c> with <c>mount</c>, <c>sizes</c>, <c>types</c>, <c>modifiers</c> or
///     <c>removed</c>;
///     <c>modules</c> with <c>mount</c>, <c>type</c>, <c>slots</c>), <c>traits</c> (trait ids) and <c>requires</c> (the
///     <c>mod:&lt;id&gt;</c> items it needs, which must include its chassis if that is a modded one). Comments are allowed
///     and unknown fields are errors, so a misspelt field doesn't silently fall back to a default.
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

        var traits = dto.Traits ?? [];
        if (traits.Any(trait => string.IsNullOrWhiteSpace(trait)))
            errors.Add($"{where}: a trait id is blank");
        foreach (var trait in traits.Where(trait => !string.IsNullOrWhiteSpace(trait)).GroupBy(trait => trait!, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add($"{where}: trait '{trait.Key}' is listed more than once");

        var (loadout, locked) = LoadoutJson.ToLoadout(dto.Weapons, dto.Modules, where, errors, lockable: true);
        errors.AddRange(ModRequirement.Problems(dto.Requires, where, chassis));
        return new Variant(id, dto.Designation ?? "", dto.Nickname, chassis, loadout, availability.Distinct().ToList(), dto.Price, locked,
            ToMounts(dto.Mounts, where, errors), traits.Select(trait => trait ?? "").ToList(), (dto.Requires ?? []).Select(r => r ?? "").ToList());
    }

    private static MountChanges ToMounts(MountsDto? dto, string where, List<string> errors)
    {
        var weapons = (dto?.Weapons ?? []).Select(w => w ?? new WeaponMountDto()).ToList();
        foreach (var weapon in weapons)
        {
            if (weapon.Mount < 0)
                errors.Add($"{where}: each changed weapon mount needs a mount");
            var changesWhatItTakes = weapon.Sizes != null || weapon.Types != null || weapon.Modifiers != null;
            if (weapon.Removed && changesWhatItTakes)
                errors.Add($"{where}: weapon mount {weapon.Mount} is removed; it takes no sizes, types or modifiers");
            else if (!weapon.Removed && !changesWhatItTakes)
                errors.Add($"{where}: weapon mount {weapon.Mount} changes nothing; give sizes, types or modifiers, or remove it");
            if (weapon.Sizes is { Count: 0 } || weapon.Types is { Count: 0 })
                errors.Add($"{where}: weapon mount {weapon.Mount} needs at least one size and type");
            if ((weapon.Modifiers ?? []).Any(modifier => string.IsNullOrWhiteSpace(modifier?.Type)))
                errors.Add($"{where}: weapon mount {weapon.Mount}: each modifier needs a type");
        }

        var modules = (dto?.Modules ?? []).Select(m => m ?? new ModuleMountDto()).ToList();
        foreach (var module in modules)
        {
            if (module.Mount < 0)
                errors.Add($"{where}: each changed module mount needs a mount");
            if (module.Type == null && module.Slots == null)
                errors.Add($"{where}: module mount {module.Mount} changes nothing; give a type or slots");
            if (module.Slots < 1)
                errors.Add($"{where}: module mount {module.Mount} needs at least one slot");
        }

        foreach (var mount in weapons.GroupBy(w => w.Mount).Where(g => g.Count() > 1))
            errors.Add($"{where}: weapon mount {mount.Key} is changed more than once");
        foreach (var mount in modules.GroupBy(m => m.Mount).Where(g => g.Count() > 1))
            errors.Add($"{where}: module mount {mount.Key} is changed more than once");

        return new MountChanges(
            weapons.Select(w => new WeaponMountChange(w.Mount, w.Sizes, w.Types,
                w.Modifiers?.Select(m => new MountModifierSpec(m?.Type ?? "", m?.Amount ?? 0)).ToList(), w.Removed)).ToList(),
            modules.Select(m => new ModuleMountChange(m.Mount, m.Type, m.Slots)).ToList());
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
        public MountsDto? Mounts { get; set; }
        public List<string?>? Traits { get; set; }
        public List<string?>? Requires { get; set; }
    }

    private sealed class MountsDto
    {
        public List<WeaponMountDto?>? Weapons { get; set; }
        public List<ModuleMountDto?>? Modules { get; set; }
    }

    private sealed class WeaponMountDto
    {
        public int Mount { get; set; } = -1;
        public List<string>? Sizes { get; set; }
        public List<string>? Types { get; set; }
        public List<ModifierDto?>? Modifiers { get; set; }
        public bool Removed { get; set; }
    }

    private sealed class ModifierDto
    {
        public string? Type { get; set; }
        public double Amount { get; set; }
    }

    private sealed class ModuleMountDto
    {
        public int Mount { get; set; } = -1;
        public string? Type { get; set; }
        public int? Slots { get; set; }
    }
}
