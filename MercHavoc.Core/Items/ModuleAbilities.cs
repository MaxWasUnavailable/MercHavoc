using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Items;

/// <summary>A spawned weapon's recharge: whether it recharges over time, its reload time and its recharge delay, in seconds.</summary>
/// <param name="Recharges">True for a weapon that gets rounds back one at a time once it stops firing (the game's lasers, autoloaders).</param>
/// <param name="ReloadTime">
///     Its reload time: a recharging weapon gets a round back every reload time over its magazine, and fired dry reloads in
///     full in that time.
/// </param>
/// <param name="Delay">The time it waits after it stops firing before the first round comes back.</param>
public sealed record WeaponRecharge(bool Recharges, double ReloadTime, double Delay);

/// <summary>
///     What the abilities of the modules fitted to a vehicle do to it as it spawns, by factor: the game values no module
///     modifier reaches, scaled on the spawned vehicle. The percentages of each ability kind add up over the fitted modules'
///     item variants and their traits, never below a tenth of the value (<see cref="TraitRules" />). <c>strength</c> scales a
///     module's game modifiers, not its abilities.
/// </summary>
/// <param name="ShieldDelay">What the shield's regeneration delay is multiplied by.</param>
/// <param name="Recharge">
///     What a recharging weapon's recharge rate is multiplied by: its reload time is divided by it, as the game uses one reload
///     time for both, so its reload when fired dry is as much shorter. An autoloader's own rate is multiplied alike
///     (<see cref="WeaponAutoloader.TopUpTime" />).
/// </param>
/// <param name="RechargeDelay">What a recharging weapon's recharge delay is multiplied by.</param>
public sealed record ModuleAbilities(double ShieldDelay, double Recharge, double RechargeDelay)
{
    /// <summary>No ability: every value as the game has it.</summary>
    public static readonly ModuleAbilities None = new(1, 1, 1);

    /// <summary>The effect kinds that are abilities, which apply to the vehicle as it spawns rather than to the module's data.</summary>
    public static readonly IReadOnlyList<TraitEffectKind> Kinds = [TraitEffectKind.ShieldDelay, TraitEffectKind.Recharge, TraitEffectKind.RechargeDelay];

    /// <summary>True if the modules have no ability.</summary>
    public bool IsNone => this == None;

    /// <summary>The abilities of <paramref name="modules" />, the item variants of the modules fitted to a vehicle, one per fitted module.</summary>
    public static ModuleAbilities Of(IEnumerable<ItemVariant> modules)
    {
        var effects = modules.SelectMany(module => module.AllEffects).Where(effect => Kinds.Contains(effect.Kind)).ToList();
        return new ModuleAbilities(Factor(TraitEffectKind.ShieldDelay), Factor(TraitEffectKind.Recharge), Factor(TraitEffectKind.RechargeDelay));

        double Factor(TraitEffectKind kind) => StatRounding.Round(TraitRules.Factor(effects, kind));
    }

    /// <summary>The shield's regeneration delay of <paramref name="delay" /> seconds with the abilities.</summary>
    public double ShieldDelayOf(double delay) => StatRounding.Round(delay * ShieldDelay);

    /// <summary>
    ///     <paramref name="weapon" />, as it spawned, with the abilities: a recharging weapon's reload time divided by
    ///     <see cref="Recharge" /> and its delay multiplied by <see cref="RechargeDelay" />; any other weapon as it is. They scale
    ///     what the weapon spawned with, so they combine with the weapon's own: an item variant's reload time effect and an
    ///     autoloader's delay are on its template, and the vehicle's reload speed divides the reload time again as it fires.
    /// </summary>
    public WeaponRecharge Recharging(WeaponRecharge weapon) => weapon.Recharges
        ? weapon with { ReloadTime = StatRounding.Round(weapon.ReloadTime / Recharge), Delay = StatRounding.Round(weapon.Delay * RechargeDelay) }
        : weapon;
}
