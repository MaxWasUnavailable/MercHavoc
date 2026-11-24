using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Traits;

/// <summary>
///     Reads the <c>effects</c> of a trait or an item variant. An effect names its <c>kind</c> and gives what that kind
///     takes: <c>chassisStat</c> a <c>stat</c> and a <c>percent</c> or an <c>amount</c> to add; <c>vehicleModifier</c> a
///     <c>modifier</c> and an <c>amount</c>; <c>mountModifier</c> a <c>modifier</c>, an <c>amount</c> and optionally the
///     weapon <c>mounts</c> (every one if left out); <c>magazine</c> a <c>percent</c>, an <c>amount</c> of rounds to add or
///     both, read as an effect each; every other kind a <c>percent</c>. Unknown kinds and fields a kind doesn't take are errors.
/// </summary>
internal static class TraitEffectList
{
    private static readonly Dictionary<string, TraitEffectKind> Kinds = Enum.GetValues(typeof(TraitEffectKind)).Cast<TraitEffectKind>()
        .ToDictionary(kind => kind.Name(), kind => kind, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, ChassisStat> Stats = Enum.GetValues(typeof(ChassisStat)).Cast<ChassisStat>()
        .ToDictionary(stat => stat.ToString(), stat => stat, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     The effects of <paramref name="dtos" />, each of a kind that applies to one of <paramref name="targets" />; the
    ///     problems are added to <paramref name="errors" />, each starting with <paramref name="where" />.
    ///     <paramref name="owner" /> is what has the effects, such as "a weapon trait".
    /// </summary>
    public static IReadOnlyList<TraitEffect> Read(IEnumerable<TraitEffectDto?>? dtos, IReadOnlyList<TraitTarget> targets, string owner, string where, List<string> errors) =>
        (dtos ?? []).SelectMany((dto, i) => ToEffects(dto ?? new TraitEffectDto(), targets, owner, $"{where}, effect {i + 1}", errors)).ToList();

    private static IReadOnlyList<TraitEffect> ToEffects(TraitEffectDto dto, IReadOnlyList<TraitTarget> targets, string owner, string where, List<string> errors)
    {
        if (dto.Kind == null || !Kinds.TryGetValue(dto.Kind, out var kind))
        {
            errors.Add($"{where}: {(dto.Kind == null ? "the kind is missing" : $"unknown effect kind '{dto.Kind}'")}; expected " +
                       string.Join(", ", Kinds.Where(known => AppliesToAny(known.Value, targets)).Select(known => known.Key)));
            return [];
        }

        if (!AppliesToAny(kind, targets))
        {
            errors.Add($"{where}: {owner} doesn't take the effect kind '{dto.Kind}'");
            return [];
        }

        var count = errors.Count;
        var modifierKind = kind is TraitEffectKind.VehicleModifier or TraitEffectKind.MountModifier;
        Unexpected(dto.Stat != null && kind != TraitEffectKind.ChassisStat, "stat");
        Unexpected(dto.Modifier != null && !modifierKind, "modifier");
        Unexpected(dto.Mounts != null && kind != TraitEffectKind.MountModifier, "mounts");
        var addingKind = kind is TraitEffectKind.ChassisStat or TraitEffectKind.Magazine;
        Unexpected(dto.Amount != null && !modifierKind && !addingKind, "amount");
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
        else if (kind == TraitEffectKind.Magazine && dto.Amount != null && !IsRounds(dto.Amount.Value))
            errors.Add($"{where}: the amount must be a whole number of rounds other than 0, at most {ContentNumber.MaxAmount:0} either way");
        else if ((dto.Percent != null || kind != TraitEffectKind.Magazine || dto.Amount == null) && !ContentNumber.IsPercent(dto.Percent ?? 0))
            errors.Add($"{where}: the percent must be other than 0, above -100 and at most {ContentNumber.MaxPercent:0}");

        if (errors.Count > count)
            return [];
        var effects = new List<TraitEffect>();
        if (dto.Percent != null)
            effects.Add(new TraitEffect(kind, dto.Percent.Value, stat));
        if (dto.Amount != null)
            effects.Add(new TraitEffect(kind, dto.Amount.Value, stat, modifier, dto.Mounts, addingKind));
        return effects;

        void Unexpected(bool present, string field)
        {
            if (present)
                errors.Add($"{where}: a {dto.Kind} effect doesn't take '{field}'");
        }
    }

    private static bool IsRounds(double amount) => ContentNumber.IsAmount(amount) && amount % 1 == 0;

    private static bool AppliesToAny(TraitEffectKind kind, IReadOnlyList<TraitTarget> targets) => targets.Any(target => kind.AppliesTo(target));
}

/// <summary>The JSON shape of an effect. Field names match case-insensitively.</summary>
internal sealed class TraitEffectDto
{
    public string? Kind { get; set; }
    public string? Stat { get; set; }
    public string? Modifier { get; set; }
    public double? Percent { get; set; }
    public double? Amount { get; set; }
    public List<int>? Mounts { get; set; }
}
