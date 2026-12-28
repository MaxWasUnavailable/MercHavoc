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

/// <summary>
///     The kinds of effect a trait or an item variant can have, those of items in the order a player sees them. Each kind has
///     its own handler; content combines them but can't add kinds.
/// </summary>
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

    /// <summary>Changes the damage a weapon deals by a percentage.</summary>
    Damage,

    /// <summary>Changes a weapon's shots per second by a percentage.</summary>
    FireRate,

    /// <summary>Changes a weapon's magazine by a percentage or a number of rounds.</summary>
    Magazine,

    /// <summary>Changes a weapon's reload time by a percentage.</summary>
    ReloadTime,

    /// <summary>Changes a weapon's spread by a percentage.</summary>
    Spread,

    /// <summary>Changes a weapon's recoil by a percentage.</summary>
    Recoil,

    /// <summary>Changes the amount of every modifier of a module by a percentage.</summary>
    Strength,

    /// <summary>Changes a module's weight by a percentage.</summary>
    Weight,

    /// <summary>Changes the time a vehicle's shield waits after a hit before it regenerates by a percentage, as the vehicle spawns.</summary>
    ShieldDelay,

    /// <summary>Changes the rate a vehicle's recharging weapons get rounds back by a percentage, as the vehicle spawns.</summary>
    Recharge,

    /// <summary>Changes the time a vehicle's recharging weapons wait after firing before they recharge by a percentage, as the vehicle spawns.</summary>
    RechargeDelay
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
        [TraitEffectKind.Damage] = [TraitTarget.Weapon],
        [TraitEffectKind.FireRate] = [TraitTarget.Weapon],
        [TraitEffectKind.Magazine] = [TraitTarget.Weapon],
        [TraitEffectKind.ReloadTime] = [TraitTarget.Weapon],
        [TraitEffectKind.Spread] = [TraitTarget.Weapon],
        [TraitEffectKind.Recoil] = [TraitTarget.Weapon],
        [TraitEffectKind.Strength] = [TraitTarget.Module],
        [TraitEffectKind.Weight] = [TraitTarget.Module],
        [TraitEffectKind.ShieldDelay] = [TraitTarget.Module],
        [TraitEffectKind.Recharge] = [TraitTarget.Module],
        [TraitEffectKind.RechargeDelay] = [TraitTarget.Module]
    };

    /// <summary>True if a trait of <paramref name="target" />, or an item variant of it, can have an effect of this kind.</summary>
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

/// <summary>One effect of a trait or an item variant.</summary>
/// <param name="Kind">What the effect changes.</param>
/// <param name="Amount">
///     The change: the game's modifier amount for vehicle and mount modifiers, an amount if <paramref name="Added" />, and a
///     percentage otherwise.
/// </param>
/// <param name="Stat">The chassis stat of a chassis stat effect; null otherwise.</param>
/// <param name="Modifier">The game's name of the modifier of a vehicle or mount modifier effect; null otherwise.</param>
/// <param name="Mounts">The weapon mounts a mount modifier applies to; null for every weapon mount.</param>
/// <param name="Added">True for a chassis stat or magazine effect that adds <paramref name="Amount" /> rather than a percentage.</param>
public sealed record TraitEffect(
    TraitEffectKind Kind,
    double Amount,
    ChassisStat? Stat = null,
    string? Modifier = null,
    IReadOnlyList<int>? Mounts = null,
    bool Added = false)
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

    /// <summary>The effect for the player, its <see cref="Label" /> and <see cref="Change" />: "armor +15%", "reload speed +10%" or "upkeep -20%".</summary>
    [JsonIgnore]
    public string Summary => $"{Label} {Change}";

    /// <summary>What the effect changes, for the player, by the name the game's cards give a stat they show, such as "armor", "ROF" or "reload time".</summary>
    [JsonIgnore]
    public string Label => Kind switch
    {
        TraitEffectKind.ChassisStat => StatName(Stat),
        TraitEffectKind.VehicleModifier or TraitEffectKind.MountModifier => ModifierName(Modifier),
        TraitEffectKind.Speed => "speed",
        TraitEffectKind.RepairCost => "repair cost",
        TraitEffectKind.Upkeep => "upkeep",
        TraitEffectKind.SectionPassThrough => "hits passed from weapon sections to the hull",
        TraitEffectKind.Damage => "damage",
        TraitEffectKind.FireRate => "ROF",
        TraitEffectKind.Magazine => "mag size",
        TraitEffectKind.ReloadTime => "reload time",
        TraitEffectKind.Spread => "spread",
        TraitEffectKind.Recoil => "recoil",
        TraitEffectKind.Strength => "strength",
        TraitEffectKind.Weight => "weight",
        TraitEffectKind.ShieldDelay => "shield delay",
        TraitEffectKind.Recharge => "recharge",
        TraitEffectKind.RechargeDelay => "recharge delay",
        _ => throw new InvalidOperationException($"The effect kind {Kind} has no label")
    };

    /// <summary>The change for the player, such as "+15%" or "-2".</summary>
    [JsonIgnore]
    public string Change => Kind switch
    {
        TraitEffectKind.VehicleModifier when Modifier == "RadarRange" => Signed(Amount),
        TraitEffectKind.VehicleModifier => Percent(Amount * 100),
        TraitEffectKind.MountModifier when Modifier == "RecoilModifier" => $"{Percent((Amount - 1) * 100)}{OnMounts()}",
        TraitEffectKind.MountModifier => $"{Percent(Amount * 100)}{OnMounts()}",
        _ => Added ? Signed(Amount) : Percent(Amount)
    };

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
        "RadarRange" => "radar range",
        "RecoilModifier" => "recoil",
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
    /// <summary>The effects for the player, such as "armor +15%, speed -10%"; an item trait's, a row of its own, are capitalised and in kind order: "Reload time -15%, spread +20%".</summary>
    [JsonIgnore]
    public string Summary => Target == TraitTarget.Unit ? string.Join(", ", Effects.Select(effect => effect.Summary)) : ItemEffectText.Line(Effects);
}
