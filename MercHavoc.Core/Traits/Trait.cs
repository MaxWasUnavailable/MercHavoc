using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Traits;

/// <summary>What a trait changes.</summary>
public enum TraitTarget
{
    /// <summary>A unit, through its chassis variant.</summary>
    Unit,

    /// <summary>A weapon, through its item variant.</summary>
    Weapon,

    /// <summary>A module, through its item variant.</summary>
    Module
}

/// <summary>The kinds of effect a trait can have. Each kind has its own handler; content combines them but can't add kinds.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum TraitEffectKind
{
    /// <summary>Changes a chassis stat (<see cref="ChassisStat" />) by a percentage or an amount, on the unit's own vehicle data.</summary>
    ChassisStat,

    /// <summary>Adds one of the game's vehicle modifiers (<see cref="TraitEffect.VehicleModifiers" />) to the unit's own vehicle data.</summary>
    VehicleModifier,

    /// <summary>Adds one of the game's mount modifiers (<see cref="TraitEffect.MountModifiers" />) to weapon mounts of the unit's own vehicle data.</summary>
    MountModifier,

    /// <summary>Changes the unit's top speed by a percentage.</summary>
    Speed,

    /// <summary>Changes what repairing the unit costs by a percentage.</summary>
    RepairCost,

    /// <summary>Changes the unit's monthly upkeep by a percentage.</summary>
    Upkeep,

    /// <summary>Changes the share of a hit on a weapon section that passes through to the hull by a percentage.</summary>
    SectionPassThrough,

    /// <summary>Changes a weapon's reload time by a percentage.</summary>
    ReloadTime,

    /// <summary>Changes a weapon's magazine by a percentage or a number of rounds.</summary>
    Magazine,

    /// <summary>Changes a weapon's shots per second by a percentage.</summary>
    FireRate,

    /// <summary>Changes a weapon's spread by a percentage.</summary>
    Spread,

    /// <summary>Changes a weapon's recoil by a percentage.</summary>
    Recoil,

    /// <summary>Changes the damage a weapon deals by a percentage.</summary>
    Damage,

    /// <summary>Locks a weapon for a short time, by a percent chance per round fired.</summary>
    Jam,

    /// <summary>Locks a weapon that fires a number of rounds without letting up, until it is cold.</summary>
    Overheat,

    /// <summary>Changes the amount of every modifier of a module by a percentage.</summary>
    Strength,

    /// <summary>Changes a module's weight by a percentage.</summary>
    Weight
}

/// <summary>The trait targets' names and effect kinds.</summary>
public static class TraitTargets
{
    private static readonly Dictionary<TraitEffectKind, IReadOnlyList<TraitTarget>> KindTargets = new()
    {
        [TraitEffectKind.ChassisStat] = [TraitTarget.Unit],
        [TraitEffectKind.VehicleModifier] = [TraitTarget.Unit],
        [TraitEffectKind.MountModifier] = [TraitTarget.Unit],
        [TraitEffectKind.Speed] = [TraitTarget.Unit],
        [TraitEffectKind.RepairCost] = [TraitTarget.Unit],
        [TraitEffectKind.Upkeep] = [TraitTarget.Unit],
        [TraitEffectKind.SectionPassThrough] = [TraitTarget.Unit],
        [TraitEffectKind.ReloadTime] = [TraitTarget.Weapon],
        [TraitEffectKind.Magazine] = [TraitTarget.Weapon],
        [TraitEffectKind.FireRate] = [TraitTarget.Weapon],
        [TraitEffectKind.Spread] = [TraitTarget.Weapon],
        [TraitEffectKind.Recoil] = [TraitTarget.Weapon],
        [TraitEffectKind.Damage] = [TraitTarget.Weapon],
        [TraitEffectKind.Jam] = [TraitTarget.Weapon],
        [TraitEffectKind.Overheat] = [TraitTarget.Weapon],
        [TraitEffectKind.Strength] = [TraitTarget.Module],
        [TraitEffectKind.Weight] = [TraitTarget.Module]
    };

    /// <summary>True if a trait of <paramref name="target" /> can have an effect of this kind.</summary>
    public static bool AppliesTo(this TraitEffectKind kind, TraitTarget target) => KindTargets[kind].Contains(target);

    /// <summary>The kind's name, as trait files and problems spell it.</summary>
    public static string Name(this TraitEffectKind kind)
    {
        var name = kind.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    /// <summary>The target's name, as trait files and problems spell it.</summary>
    public static string Name(this TraitTarget target) => target.ToString().ToLowerInvariant();
}

/// <summary>A chassis stat a <see cref="TraitEffectKind.ChassisStat" /> effect changes.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum ChassisStat
{
    /// <summary>Maximum structure health.</summary>
    Health,

    /// <summary>Maximum armor.</summary>
    Armor,

    /// <summary>Maximum shield.</summary>
    Shield,

    /// <summary>Health regeneration rate.</summary>
    HealthRegeneration,

    /// <summary>Armor regeneration rate.</summary>
    ArmorRegeneration,

    /// <summary>Shield regeneration rate.</summary>
    ShieldRegeneration
}

/// <summary>One effect of a trait.</summary>
/// <param name="Kind">What the effect changes.</param>
/// <param name="Amount">
///     The change: the game's modifier amount for vehicle and mount modifiers, the rounds from cold to the limit for an
///     overheat effect, an amount if <paramref name="Added" />, and a percentage otherwise.
/// </param>
/// <param name="Stat">The chassis stat of a chassis stat effect; null otherwise.</param>
/// <param name="Modifier">The game's name of the modifier of a vehicle or mount modifier effect; null otherwise.</param>
/// <param name="Mounts">The weapon mounts a mount modifier applies to; null for every weapon mount.</param>
/// <param name="Added">True for a chassis stat or magazine effect that adds <paramref name="Amount" /> rather than a percentage.</param>
/// <param name="CoolSeconds">The seconds from the limit to cold of an overheat effect, null otherwise; not saved, since a saved unit only holds unit traits.</param>
public sealed record TraitEffect(
    TraitEffectKind Kind,
    double Amount,
    ChassisStat? Stat = null,
    string? Modifier = null,
    IReadOnlyList<int>? Mounts = null,
    bool Added = false,
    [property: JsonIgnore] double? CoolSeconds = null)
{
    /// <summary>
    ///     The vehicle modifiers a trait can add: those the game applies to a player vehicle (<c>ReloadSpeed</c> in
    ///     <c>P_WeaponSpawner</c>, <c>RadarRange</c> in
    ///     <c>TacRadarHandler</c>, all through <c>ModifierHelperClass</c>). The other types are only shown in stats or
    ///     work through components of the vehicle's model.
    /// </summary>
    public static readonly IReadOnlyList<string> VehicleModifiers = ["ReloadSpeed", "RadarRange"];

    /// <summary>The mount modifiers a trait can add, which <c>P_WeaponSpawner</c> applies to the weapon on the mount.</summary>
    public static readonly IReadOnlyList<string> MountModifiers = ["ReloadSpeed", "RecoilModifier"];

    /// <summary>True if the effect changes the unit's vehicle data, so the unit needs its own copy of it.</summary>
    [JsonIgnore]
    public bool ChangesVehicleData => Kind is TraitEffectKind.ChassisStat or TraitEffectKind.VehicleModifier or TraitEffectKind.MountModifier;

    /// <summary>The effect for the player, such as "armor +15%", "reload speed +10%" or "upkeep -20%".</summary>
    [JsonIgnore]
    public string Summary => Kind switch
    {
        TraitEffectKind.ChassisStat => $"{StatName(Stat)} {Change()}",
        TraitEffectKind.VehicleModifier when Modifier == "RadarRange" => $"radar range {Signed(Amount)}",
        TraitEffectKind.VehicleModifier => $"{ModifierName(Modifier)} {Percent(Amount * 100)}",
        TraitEffectKind.MountModifier when Modifier == "RecoilModifier" => $"recoil {Percent((Amount - 1) * 100)}{OnMounts()}",
        TraitEffectKind.MountModifier => $"{ModifierName(Modifier)} {Percent(Amount * 100)}{OnMounts()}",
        TraitEffectKind.Speed => $"top speed {Percent(Amount)}",
        TraitEffectKind.RepairCost => $"repair cost {Percent(Amount)}",
        TraitEffectKind.Upkeep => $"upkeep {Percent(Amount)}",
        TraitEffectKind.SectionPassThrough => $"hits passed from weapon sections to the hull {Percent(Amount)}",
        TraitEffectKind.ReloadTime => $"reload time {Percent(Amount)}",
        TraitEffectKind.Magazine => $"magazine {Change()}",
        TraitEffectKind.FireRate => $"fire rate {Percent(Amount)}",
        TraitEffectKind.Spread => $"spread {Percent(Amount)}",
        TraitEffectKind.Recoil => $"recoil {Percent(Amount)}",
        TraitEffectKind.Damage => $"damage {Percent(Amount)}",
        TraitEffectKind.Jam => $"jams {Amount.ToString("0.#", CultureInfo.InvariantCulture)}%",
        TraitEffectKind.Overheat => $"overheats after {Amount:0} shot{(Amount == 1 ? "" : "s")}",
        TraitEffectKind.Strength => $"strength {Percent(Amount)}",
        TraitEffectKind.Weight => $"weight {Percent(Amount)}",
        _ => throw new InvalidOperationException($"The effect kind {Kind} has no summary")
    };

    private string Change() => Added ? Signed(Amount) : Percent(Amount);

    private string OnMounts() => Mounts == null ? "" : $" on weapon mount{(Mounts.Count == 1 ? "" : "s")} {string.Join(", ", Mounts.Select(m => m + 1))}";

    private static string StatName(ChassisStat? stat) => stat switch
    {
        ChassisStat.HealthRegeneration => "health regeneration",
        ChassisStat.ArmorRegeneration => "armor regeneration",
        ChassisStat.ShieldRegeneration => "shield regeneration",
        _ => stat?.ToString().ToLowerInvariant() ?? "stat"
    };

    private static string ModifierName(string? modifier) => modifier switch
    {
        "ReloadSpeed" => "reload speed",
        _ => modifier ?? "modifier"
    };

    private static string Percent(double percent) => $"{Signed(percent)}%";

    private static string Signed(double amount) => amount.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture);
}

/// <summary>A named difference of a variant from its stock chassis or item, for better or worse, with the effects it has.</summary>
/// <param name="Id">Stable identifier, which variant files list.</param>
/// <param name="Name">The trait's name for the player.</param>
/// <param name="Description">What a unit trait is, for the player; empty for an item trait.</param>
/// <param name="Effects">What the trait changes; at least one.</param>
/// <param name="Target">What the trait is for; not saved, since a saved unit only holds unit traits.</param>
public sealed record Trait(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<TraitEffect> Effects,
    [property: JsonIgnore] TraitTarget Target = TraitTarget.Unit)
{
    /// <summary>The effects for the player, such as "armor +15%, top speed -10%"; an item trait's, a row of its own, are capitalised: "Reload time -15%".</summary>
    [JsonIgnore]
    public string Summary
    {
        get
        {
            var summary = string.Join(", ", Effects.Select(effect => effect.Summary));
            return Target == TraitTarget.Unit ? summary : char.ToUpperInvariant(summary[0]) + summary.Substring(1);
        }
    }
}
