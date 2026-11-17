using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Traits;

/// <summary>
///     The traits of the trait content file, by id: JSON with a <c>schemaVersion</c> and a list of <c>traits</c>, each
///     with an <c>id</c>, a <c>name</c>, a <c>description</c> and its <c>effects</c>. An effect names its <c>kind</c>
///     and gives what that kind takes: <c>chassisStat</c> a <c>stat</c> and a <c>percent</c> or an <c>amount</c> to
///     add; <c>vehicleModifier</c> a <c>modifier</c> and an <c>amount</c>; <c>mountModifier</c> a <c>modifier</c>, an
///     <c>amount</c> and optionally
///     the weapon <c>mounts</c> (every one if left out); <c>speed</c>, <c>repairCost</c>, <c>upkeep</c> and
///     <c>sectionPassThrough</c> a <c>percent</c>. Comments are allowed; unknown fields, kinds and fields a kind doesn't
///     take are errors, so a misspelt field doesn't silently change nothing. A trait with problems is left out.
/// </summary>
public sealed class TraitBook
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private static readonly Dictionary<string, TraitEffectKind> Kinds = Enum.GetValues(typeof(TraitEffectKind)).Cast<TraitEffectKind>()
        .ToDictionary(kind => char.ToLowerInvariant(kind.ToString()[0]) + kind.ToString().Substring(1), kind => kind, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, ChassisStat> Stats = Enum.GetValues(typeof(ChassisStat)).Cast<ChassisStat>()
        .ToDictionary(stat => stat.ToString(), stat => stat, StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, Trait> _traits = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a book of <paramref name="traits" />; a trait whose id is taken is reported in <see cref="Errors" />.</summary>
    public TraitBook(IEnumerable<Trait> traits, IEnumerable<string>? errors = null)
    {
        var problems = (errors ?? []).ToList();
        var all = new List<Trait>();
        foreach (var trait in traits)
            if (_traits.ContainsKey(trait.Id))
                problems.Add($"Trait '{trait.Id}': the id is used more than once");
            else
            {
                _traits.Add(trait.Id, trait);
                all.Add(trait);
            }

        All = all;
        Errors = problems;
    }

    /// <summary>A book without traits.</summary>
    public static TraitBook Empty { get; } = new([]);

    /// <summary>The traits, in file order.</summary>
    public IReadOnlyList<Trait> All { get; }

    /// <summary>Problems found in the file; a trait with problems is left out of <see cref="All" />.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>The trait with id <paramref name="id" />, or null if there is none.</summary>
    public Trait? Find(string id) => _traits.TryGetValue(id, out var trait) ? trait : null;

    /// <summary>Parses a trait file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static TraitBook Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid trait file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid trait file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported trait file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var traits = new List<Trait>();
        foreach (var (dto, index) in (file.Traits ?? []).Select((dto, index) => (dto ?? new TraitDto(), index)))
        {
            var traitErrors = new List<string>();
            var trait = ToTrait(dto, index, traitErrors);
            errors.AddRange(traitErrors);
            if (traitErrors.Count == 0)
                traits.Add(trait);
        }

        return new TraitBook(traits, errors);
    }

    private static TraitBook Failed(string error) => new([], [error]);

    private static Trait ToTrait(TraitDto dto, int index, List<string> errors)
    {
        var id = dto.Id ?? "";
        var where = $"Trait '{(id == "" ? $"#{index + 1}" : id)}'";
        if (!ContentId.IsValid(id))
            errors.Add($"{where}: {ContentId.Rule}");
        if (string.IsNullOrWhiteSpace(dto.Name))
            errors.Add($"{where}: the name is missing");
        if (string.IsNullOrWhiteSpace(dto.Description))
            errors.Add($"{where}: the description is missing");
        if (dto.Effects == null || dto.Effects.Count == 0)
            errors.Add($"{where}: it has no effects");

        var effects = (dto.Effects ?? []).Select((effect, i) => ToEffect(effect ?? new EffectDto(), $"{where}, effect {i + 1}", errors)).ToList();
        return new Trait(id, dto.Name ?? "", dto.Description ?? "", effects.Where(effect => effect != null).Select(effect => effect!).ToList());
    }

    private static TraitEffect? ToEffect(EffectDto dto, string where, List<string> errors)
    {
        if (dto.Kind == null || !Kinds.TryGetValue(dto.Kind, out var kind))
        {
            errors.Add($"{where}: {(dto.Kind == null ? "the kind is missing" : $"unknown effect kind '{dto.Kind}'")}; expected {string.Join(", ", Kinds.Keys)}");
            return null;
        }

        var count = errors.Count;
        var modifierKind = kind is TraitEffectKind.VehicleModifier or TraitEffectKind.MountModifier;
        Unexpected(dto.Stat != null && kind != TraitEffectKind.ChassisStat, "stat");
        Unexpected(dto.Modifier != null && !modifierKind, "modifier");
        Unexpected(dto.Mounts != null && kind != TraitEffectKind.MountModifier, "mounts");
        var added = kind == TraitEffectKind.ChassisStat && dto.Amount != null;
        Unexpected(dto.Amount != null && !modifierKind && kind != TraitEffectKind.ChassisStat, "amount");
        Unexpected(dto.Percent != null && modifierKind, "percent");

        ChassisStat? stat = null;
        if (kind == TraitEffectKind.ChassisStat)
            if (dto.Stat != null && Stats.TryGetValue(dto.Stat, out var known))
                stat = known;
            else
                errors.Add($"{where}: {(dto.Stat == null ? "the stat is missing" : $"'{dto.Stat}' isn't a chassis stat")}; expected " +
                           string.Join(", ", Stats.Keys.Select(name => char.ToLowerInvariant(name[0]) + name.Substring(1))));

        string? modifier = null;
        if (modifierKind)
        {
            var allowed = kind == TraitEffectKind.VehicleModifier ? TraitEffect.VehicleModifiers : TraitEffect.MountModifiers;
            modifier = allowed.FirstOrDefault(name => string.Equals(name, dto.Modifier, StringComparison.OrdinalIgnoreCase));
            if (modifier == null)
                errors.Add($"{where}: {(dto.Modifier == null ? "the modifier is missing" : $"'{dto.Modifier}' isn't a modifier a trait can add")}; " +
                           $"expected {string.Join(", ", allowed)}");
            if (dto.Amount is null or 0)
                errors.Add($"{where}: the amount is missing or 0");
            else if (modifier == "RecoilModifier" && dto.Amount < 0)
                errors.Add($"{where}: a recoil amount multiplies the recoil and must be above 0");
            if (dto.Mounts is { Count: 0 } || (dto.Mounts ?? []).Any(mount => mount < 0) || (dto.Mounts ?? []).Distinct().Count() != (dto.Mounts?.Count ?? 0))
                errors.Add($"{where}: the mounts must be distinct weapon mount numbers from 0; leave them out for every mount");
        }
        else if (added)
        {
            if (dto.Percent != null || dto.Amount == 0)
                errors.Add($"{where}: a chassis stat effect takes either a percent or an amount other than 0");
        }
        else if (dto.Percent is null or 0 || dto.Percent <= -100)
            errors.Add($"{where}: the percent is missing or 0, or isn't above -100");

        return errors.Count > count ? null : new TraitEffect(kind, (modifierKind || added ? dto.Amount : dto.Percent) ?? 0, stat, modifier, dto.Mounts, added);

        void Unexpected(bool present, string field)
        {
            if (present)
                errors.Add($"{where}: a {dto.Kind} effect doesn't take '{field}'");
        }
    }

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<TraitDto?>? Traits { get; set; }
    }

    private sealed class TraitDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public List<EffectDto?>? Effects { get; set; }
    }

    private sealed class EffectDto
    {
        public string? Kind { get; set; }
        public string? Stat { get; set; }
        public string? Modifier { get; set; }
        public double? Percent { get; set; }
        public double? Amount { get; set; }
        public List<int>? Mounts { get; set; }
    }
}
