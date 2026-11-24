using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Traits;

/// <summary>
///     The traits of every trait file, by id. A trait file is JSON with a <c>schemaVersion</c>, the <c>target</c> of its
///     traits (<c>unit</c>, <c>weapon</c> or <c>module</c>) and a list of <c>traits</c>, each with an <c>id</c> used once
///     across all files, a <c>name</c>, a <c>description</c> (unit traits only) and its <c>effects</c>. The effects are
///     read by <see cref="TraitEffectList" />, each of a kind that applies to the file's target. Comments are allowed and
///     unknown fields are errors, so a misspelt field doesn't silently change nothing. A trait with problems is left out.
/// </summary>
public sealed class TraitBook
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private static readonly Dictionary<string, TraitTarget> Targets = Enum.GetValues(typeof(TraitTarget)).Cast<TraitTarget>()
        .ToDictionary(target => target.Name(), target => target, StringComparer.OrdinalIgnoreCase);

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

        var effects = TraitEffectList.Read(dto.Effects, [target], $"a {target.Name()} trait", where, errors);
        return new Trait(id, dto.Name ?? "", dto.Description ?? "", effects, target);
    }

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
        public List<TraitEffectDto?>? Effects { get; set; }
    }
}
