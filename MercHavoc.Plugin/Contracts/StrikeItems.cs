using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Items;
using MercHavoc.Core.Bases;
using MercHavoc.Plugin.Items;
using MercHavoc.Plugin.Scenarios;
using Support;
using UnityEngine;
using UnityEngine.Localization;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The support items of the base's strikes: a copy of each strike's item under the strike's name, with a prefab, shells and
///     explosions of its own (<see cref="WeaponTemplates" />) that have the strike's numbers and, where it names a weapon, the
///     look of that weapon's projectile (<see cref="RocketShell" />). The game's items and prefabs never change. Copies are made on first use, live for the session and are registered with <see cref="ItemCopies" />.
/// </summary>
internal static class StrikeItems
{
    private static readonly Dictionary<FireMission, EquipmentItemData> Made = [];

    /// <summary>The item of <paramref name="mission" />.</summary>
    /// <exception cref="InvalidOperationException">Its item isn't loaded or has no strike.</exception>
    public static EquipmentItemData Of(FireMission mission)
    {
        if (!Made.TryGetValue(mission, out var item))
            Made[mission] = item = Make(mission);
        return item;
    }

    private static EquipmentItemData Make(FireMission mission)
    {
        var effect = mission.Effect;
        if (GameItems.Load().Find(effect.Item) is not EquipmentItemData item || item.ItemPrefab == null)
            throw new InvalidOperationException($"the item '{effect.Item}' isn't loaded");
        if (item.ItemPrefab.GetComponent<PlayerStrikeHandler>() == null)
            throw new InvalidOperationException($"{GameItems.DisplayName(item)} has no strike");

        var template = WeaponTemplates.Create(item.ItemPrefab);
        try
        {
            Apply(effect, template);
        }
        catch
        {
            WeaponTemplates.Destroy(template);
            throw;
        }

        var copy = Object.Instantiate(item);
        copy.name = $"{item.name} (MercHavoc {mission.Name})";
        copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
        copy.ItemName = mission.Name;
        copy.LocalizedNameString = new LocalizedString();
        copy.ItemPrefab = template;
        ItemCopies.Add(copy);
        return copy;
    }

    // Gives the strike of template shells of its own, with the effect's numbers and look.
    private static void Apply(FireMissionEffect effect, GameObject template)
    {
        var strike = template.GetComponent<PlayerStrikeHandler>();
        var shells = WeaponTemplates.OwnProjectiles(template);
        strike._strikeAmount = effect.Shells ?? strike._strikeAmount;
        strike._radius = (float?)effect.Circle ?? strike._radius;
        strike._randomExtraDelay = (float?)effect.Seconds ?? strike._randomExtraDelay;
        foreach (var explosion in shells.SelectMany(shell => shell.GetComponentsInChildren<ExplosionHandler>(true)))
        {
            explosion._explosionDamage = effect.Damage ?? explosion._explosionDamage;
            explosion._explosionRadius = (float?)effect.Blast ?? explosion._explosionRadius;
        }

        if (effect.Rocket is { } weapon)
            foreach (var shell in shells.SelectMany(shell => shell.GetComponents<StrikeHandler>()))
                RocketShell.Dress(shell, Projectile(weapon));
    }

    private static GameObject Projectile(string weapon)
    {
        var item = GameItems.Load().Find(weapon) ?? throw new InvalidOperationException($"the weapon '{weapon}' isn't loaded");
        var launcher = item.ItemPrefab == null ? null : item.ItemPrefab.GetComponentInChildren<ProjectileWeaponHandler>(true);
        return launcher != null && launcher._bulletPrefab != null
            ? launcher._bulletPrefab
            : throw new InvalidOperationException($"{GameItems.DisplayName(item)} fires no projectile");
    }
}
