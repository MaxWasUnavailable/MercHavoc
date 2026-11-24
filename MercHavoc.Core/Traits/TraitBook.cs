using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Traits;

/// <summary>
///     The traits of every trait file, by id. A trait file is JSON with a <c>schemaVersion</c>, the <c>target</c> of its
///     traits (<c>unit</c>, <c>weapon</c> or <c>module</c>) and a list of <c>traits</c>, each with an <c>id</c> used once
///     across all files, a <c>name</c>, a <c>description</c> (unit traits only) and its <c>effects</c>. An effect names
///     its <c>kind</c>, one that applies to the file's target, and gives what that kind takes: <c>chassisStat</c> a
///     <c>stat</c> and a <c>percent</c> or an <c>amount</c> to add; <c>vehicleModifier</c> a <c>modifier</c> and an
///     <c>amount</c>; <c>mountModifier</c> a <c>modifier</c>, an <c>amount</c> and optionally the weapon <c>mounts</c>
///     (every one if left out); <c>magazine</c> a <c>percent</c>, an <c>amount</c> of rounds to add or both, read as an
///     effect each; <c>jam</c> a <c>percent</c> chance above 0 and at most 100; <c>overheat</c> the whole <c>shots</c>
///     from cold to the limit and the <c>coolSeconds</c> back; every other kind a <c>percent</c>. Comments are allowed;
///     unknown fields, kinds and fields a kind doesn't take are errors, so a misspelt field doesn't silently change
///     nothing. A trait with problems is left out.
/// </summary>
public sealed class TraitBook
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private static readonly Dictionary<string, TraitEffectKind> Kinds = Enum.GetValues(typeof(TraitEffectKind)).Cast<TraitEffectKind>()
        .ToDictionary(kind => kind.Name(), kind => kind, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, TraitTarget> Targets = Enum.GetValues(typeof(TraitTarget)).Cast<TraitTarget>()
        .ToDictionary(target => target.Name(), target => target, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, ChassisStat> Stats = Enum.GetValues(typeof(ChassisStat)).Cast<ChassisStat>()
        .ToDictionary(stat => stat.ToString(), stat => stat, StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, Trait> _traits;

    private TraitBook(IReadOnlyList<Trait> traits, IReadOnlyList<string> errors)
    {
        All = traits;
        Errors = errors;
        _traits = traits.ToDictionary(trait => trait.Id, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A book without traits.</summary>
    public static TraitBook Empty { get; } = new([], []);

    /// <summary>The traits, in load order.</summary>
    public IReadOnlyList<Trait> All { get; }

    /// <summary>Problems found in the files; a trait with problems is left out of <see cref="All" />.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>The trait with id <paramref name="id" />, or null if there is none.</summary>
    public Trait? Find(string id) => _traits.TryGetValue(id, out var trait) ? trait : null;

    /// <summary>
    ///     The trait with id <paramref name="id" />, which must be one for <paramref name="target" />; otherwise null, with the
    ///     problem added to <paramref name="errors" />. <paramref name="owner" /> is what names the trait, such as "chassis
    ///     variant".
    /// </summary>
    internal Trait? Find(string id, TraitTarget target, string owner, string where, List<string> errors)
    {
        if (Find(id) is not { } trait)
            errors.Add($"{where}: unknown trait '{id}'");
        else if (trait.Target != target)
            errors.Add($"{where}: trait '{id}' is a {trait.Target.Name()} trait; a {owner} takes {target.Name()} traits");
        else
            return trait;
        return null;
    }

    /// <summary>The problems with a content entry's list of trait ids, each starting with <paramref name="where" />: blank and repeated ids.</summary>
    internal static IEnumerable<string> ListProblems(IReadOnlyCollection<string?> ids, string where)
    {
        var named = ids.Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
        if (named.Count < ids.Count)
            yield return $"{where}: a trait id is blank";
        foreach (var repeated in named.GroupBy(id => id!, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
            yield return $"{where}: trait '{repeated.Key}' is listed more than once";
    }

    /// <summary>
    ///     The book of the trait files <paramref name="files" />, as (name, JSON) pairs read in the order given. Problems
    ///     are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static TraitBook Parse(IEnumerable<(string Source, string Json)> files)
    {
        var errors = new List<string>();
        var traits = new List<Trait>();
        var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (source, json) in files)
        foreach (var trait in ParseFile(source, json, errors))
            if (sources.TryGetValue(trait.Id, out var taken))
                errors.Add($"{source}, trait '{trait.Id}': the id is used by another trait in {taken}");
            else
            {
                sources.Add(trait.Id, source);
                traits.Add(trait);
            }

        return new TraitBook(traits, errors);
    }

    private static IReadOnlyList<Trait> ParseFile(string source, string json, List<string> errors)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"invalid trait file: {e.Message}");
        }

        if (file == null)
            return Failed("invalid trait file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"unsupported trait file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Target == null || !Targets.TryGetValue(file.Target, out var target))
            return Failed($"{(file.Target == null ? "the target is missing" : $"unknown target '{file.Target}'")}; expected {string.Join(", ", Targets.Keys)}");

        var traits = new List<Trait>();
        foreach (var (dto, index) in (file.Traits ?? []).Select((dto, index) => (dto ?? new TraitDto(), index)))
        {
            var traitErrors = new List<string>();
            var trait = ToTrait(dto, target, source, index, traitErrors);
            errors.AddRange(traitErrors);
            if (traitErrors.Count == 0)
                traits.Add(trait);
        }

        return traits;

        IReadOnlyList<Trait> Failed(string error)
        {
            errors.Add($"{source}: {error}");
            return [];
        }
    }

    private static Trait ToTrait(TraitDto dto, TraitTarget target, string source, int index, List<string> errors)
    {
        var id = dto.Id ?? "";
        var where = $"{source}, trait '{(id == "" ? $"#{index + 1}" : id)}'";
        if (!ContentId.IsValid(id))
            errors.Add($"{where}: {ContentId.Rule}");
        if (string.IsNullOrWhiteSpace(dto.Name))
            errors.Add($"{where}: the name is missing");
        if (target != TraitTarget.Unit && dto.Description != null)
            errors.Add($"{where}: a {target.Name()} trait doesn't take a description");
        if (target == TraitTarget.Unit && string.IsNullOrWhiteSpace(dto.Description))
            errors.Add($"{where}: the description is missing");
        if (dto.Effects == null || dto.Effects.Count == 0)
            errors.Add($"{where}: it has no effects");

        var effects = (dto.Effects ?? []).SelectMany((effect, i) => ToEffects(effect ?? new EffectDto(), target, $"{where}, effect {i + 1}", errors)).ToList();
        return new Trait(id, dto.Name ?? "", dto.Description ?? "", effects, target);
    }

    private static IReadOnlyList<TraitEffect> ToEffects(EffectDto dto, TraitTarget target, string where, List<string> errors)
    {
        if (dto.Kind == null || !Kinds.TryGetValue(dto.Kind, out var kind))
        {
            errors.Add($"{where}: {(dto.Kind == null ? "the kind is missing" : $"unknown effect kind '{dto.Kind}'")}; expected " +
                       string.Join(", ", Kinds.Where(known => known.Value.AppliesTo(target)).Select(known => known.Key)));
            return [];
        }

        if (!kind.AppliesTo(target))
        {
            errors.Add($"{where}: a {target.Name()} trait doesn't take the effect kind '{dto.Kind}'");
            return [];
        }

        var count = errors.Count;
        var modifierKind = kind is TraitEffectKind.VehicleModifier or TraitEffectKind.MountModifier;
        Unexpected(dto.Stat != null && kind != TraitEffectKind.ChassisStat, "stat");
        Unexpected(dto.Modifier != null && !modifierKind, "modifier");
        Unexpected(dto.Mounts != null && kind != TraitEffectKind.MountModifier, "mounts");
        var addingKind = kind is TraitEffectKind.ChassisStat or TraitEffectKind.Magazine;
        Unexpected(dto.Amount != null && !modifierKind && !addingKind, "amount");
        Unexpected(dto.Percent != null && (modifierKind || kind == TraitEffectKind.Overheat), "percent");
        Unexpected(dto.Shots != null && kind != TraitEffectKind.Overheat, "shots");
        Unexpected(dto.CoolSeconds != null && kind != TraitEffectKind.Overheat, "coolSeconds");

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
            if (!ContentNumber.IsAmount(dto.Amount ?? 0))
                errors.Add($"{where}: the amount must be other than 0 and at most {ContentNumber.MaxAmount:0} either way");
            else if (modifier == "RecoilModifier" && dto.Amount < 0)
                errors.Add($"{where}: a recoil amount multiplies the recoil and must be above 0");
            if (dto.Mounts is { Count: 0 } || (dto.Mounts ?? []).Any(mount => mount < 0) || (dto.Mounts ?? []).Distinct().Count() != (dto.Mounts?.Count ?? 0))
                errors.Add($"{where}: the mounts must be distinct weapon mount numbers from 0; leave them out for every mount");
        }
        else if (kind == TraitEffectKind.ChassisStat && dto.Amount != null)
        {
            if (dto.Percent != null || !ContentNumber.IsAmount(dto.Amount.Value))
                errors.Add($"{where}: a chassis stat effect takes either a percent or an amount, other than 0 and at most {ContentNumber.MaxAmount:0} either way");
        }
        else if (kind == TraitEffectKind.Jam)
        {
            if (dto.Percent is not (> 0 and <= 100))
                errors.Add($"{where}: the percent must be above 0 and at most 100");
        }
        else if (kind == TraitEffectKind.Overheat)
        {
            if (dto.Shots is not > 0 || !IsRounds(dto.Shots.Value) || dto.CoolSeconds is not (> 0 and <= ContentNumber.MaxAmount))
                errors.Add($"{where}: the shots (whole) and the coolSeconds must be above 0 and at most {ContentNumber.MaxAmount:0}");
        }
        else if (kind == TraitEffectKind.Magazine && dto.Amount != null && !IsRounds(dto.Amount.Value))
            errors.Add($"{where}: the amount must be a whole number of rounds other than 0, at most {ContentNumber.MaxAmount:0} either way");
        else if ((dto.Percent != null || kind != TraitEffectKind.Magazine || dto.Amount == null) && !ContentNumber.IsPercent(dto.Percent ?? 0))
            errors.Add($"{where}: the percent must be other than 0, above -100 and at most {ContentNumber.MaxPercent:0}");

        if (errors.Count > count)
            return [];
        var effects = new List<TraitEffect>();
        if (dto.Shots != null)
            effects.Add(new TraitEffect(kind, dto.Shots.Value, CoolSeconds: dto.CoolSeconds));
        if (dto.Percent != null)
            effects.Add(new TraitEffect(kind, dto.Percent.Value, stat));
        if (dto.Amount != null)
            effects.Add(new TraitEffect(kind, dto.Amount.Value, stat, modifier, dto.Mounts, addingKind));
        return effects;

        void Unexpected(bool present, string field)
        {
            if (present)
                errors.Add($"{where}: {(kind == TraitEffectKind.Overheat ? "an" : "a")} {dto.Kind} effect doesn't take '{field}'");
        }
    }

    private static bool IsRounds(double amount) => ContentNumber.IsAmount(amount) && amount % 1 == 0;

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public string? Target { get; set; }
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
        public double? Shots { get; set; }
        public double? CoolSeconds { get; set; }
        public List<int>? Mounts { get; set; }
    }
}
