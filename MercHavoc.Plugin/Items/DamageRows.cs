using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Items;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Property = ItemData.EquipmentProperty;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     The damage rows of a weapon's stat card, which the game holds as authored texts (<see cref="DamageText" />) in
///     <see cref="ItemData.Properties" />. A weapon item variant's copy has its own damage in them.
/// </summary>
internal static class DamageRows
{
    // The names of the game's property types for damage; the other rows under "Damage" are radii and ranges.
    private static readonly HashSet<string> Types = ["Kinetic", "Explosive", "Energy", "Plasma", "Fire", "EMP"];

    private static readonly HashSet<Property> Scaled = [];

    /// <summary>The damage rows of <paramref name="item" />.</summary>
    public static IEnumerable<Property> Of(ItemData item) =>
        (item.Properties ?? []).Where(row => row?.PropertyTypeData != null && Types.Contains(row.PropertyTypeData.TypeName ?? ""));

    /// <summary>True if <paramref name="row" /> shows damage that an item variant changed.</summary>
    public static bool IsScaled(Property row) => Scaled.Contains(row);

    /// <summary>
    ///     Puts the damage that <paramref name="effects" /> leave the weapon <paramref name="copy" /> of
    ///     <paramref name="baseItem" />, its effects applied, on its damage rows. A row that can't be read is logged and keeps its text.
    /// </summary>
    public static void Scale(ItemData copy, ItemData baseItem, IReadOnlyCollection<TraitEffect> effects, ILogger logger)
    {
        if (effects.All(effect => effect.Kind != TraitEffectKind.Damage))
            return;

        var factor = TraitRules.Factor(effects, TraitEffectKind.Damage);
        var dealt = Dealt(baseItem.ItemPrefab, copy.ItemPrefab);
        foreach (var row in Of(copy))
        {
            if (DamageText.Scale(row.Value, damage => dealt.TryGetValue((float)damage, out var changed) ? changed : damage * factor) is { } text)
            {
                row.Value = text;
                Scaled.Add(row);
            }
            else
            {
                logger.Warn($"{copy.ItemName}: the {row.PropertyTypeData.TypeName} damage '{row.Value}' of {GameItems.DisplayName(baseItem)} can't be read; the card shows it unchanged");
            }
        }
    }

    // What each damage of the base weapon and its projectiles is on the template, where some are rounded to whole numbers. The
    // template's prefabs are those of the base weapon in the same order.
    private static Dictionary<float, float> Dealt(GameObject weapon, GameObject template) =>
        Damages(weapon).Zip(Damages(template), (damage, changed) => (damage, changed))
            .GroupBy(pair => pair.damage)
            .ToDictionary(pairs => pairs.Key, pairs => pairs.First().changed);

    private static IEnumerable<float> Damages(GameObject weapon) =>
        PrefabReferences.Reachable(weapon).SelectMany(DamageDealer.Below).Select(dealer => dealer.Damage);
}
