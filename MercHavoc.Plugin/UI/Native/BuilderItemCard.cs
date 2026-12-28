using System.Collections.Generic;
using System.Linq;
using Helper;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Items;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The vehicle builder's item card (<see cref="ItemInformationPanel" />) of an item variant: its changes stand in brackets
///     on the rows of the stats they change, as in a <see cref="StatTable" />, and have no rows of their own. The card is
///     wider, so that the longest values leave room for the brackets. The card of any other item is the game's.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._content))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._propertiesList))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._playerLoadoutData))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._selectedEquipmentMount))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._reloadRateProperty))]
[RequiresMember(typeof(ItemInformationPanel_ModuleProperties), nameof(ItemInformationPanel_ModuleProperties._weightProperty))]
internal static class BuilderItemCard
{
    /// <summary>The self-check feature of the changes on the builder's item card.</summary>
    public const string FeatureName = "Builder item card";

    // What a variant's card is wider than the game's, in canvas units.
    private const float ExtraWidth = 80f;

    /// <summary>Puts the changes of <paramref name="item" />, which <paramref name="panel" /> has just been filled for, on its rows.</summary>
    public static void ShowChanges(ItemInformationPanel panel, ItemData item)
    {
        // The copy that GameStatPanel reads has no property list.
        if (ActiveOutfit.Company == null || panel._propertiesList == null || !Features.IsEnabled(typeof(GameStatPanel)))
            return;
        // The one row whose brackets the game leaves from the item before.
        if (panel.ModuleProperties._weightProperty != null)
            panel.ModuleProperties._weightProperty.SetModifierValue("");
        var variant = ItemVariants.Of(item);
        CardWidth.Set(panel, variant == null ? 0f : ExtraWidth);
        if (variant == null)
            return;

        var effects = variant.AllEffects;
        var shown = new HashSet<TraitEffectKind>();
        foreach (var (row, kind, change) in GameStatPanel.StatRows(panel, item, effects).ToList())
        {
            shown.Add(kind);
            if (change != null)
                Show(row, kind == TraitEffectKind.ReloadTime ? Reload(panel, row, item, effects) : change);
        }

        var listed = ListedRows(panel._propertiesList, item);
        foreach (var (row, _) in listed.Where(pair => DamageRows.IsScaled(pair.Property)))
        {
            shown.Add(TraitEffectKind.Damage);
            Show(row, StatChange.Of(effects, TraitEffectKind.Damage));
        }

        var own = listed.Where(pair => CardKeywordLines.IsOwn(pair.Property.PropertyTypeData)).Select(pair => pair.Row);
        foreach (var (row, card) in own.Zip(variant.CardRows(CardKeywordLines.Book), (row, card) => (row, card)))
            if (card.Kind is { } kind && shown.Contains(kind))
                row.gameObject.SetActive(false);
    }

    private static void Show(ItemPropertyCardHandler row, StatChange? change)
    {
        if (change == null)
            row.SetModifierValue("");
        else
            row.SetModifierValue($"({change.Text})", change.IsBetter);
    }

    // The change of a weapon's reload together with what the unit and the selected mount add, which the game counts into the
    // value; null when they cancel out.
    private static StatChange? Reload(ItemInformationPanel panel, ItemPropertyCardHandler row, ItemData item, IReadOnlyCollection<TraitEffect> effects)
    {
        var speed = item is EquipmentItemData weapon && panel._playerLoadoutData != null && panel._selectedEquipmentMount != null
            ? ModifierHelperClass.GetReloadModifier(panel._playerLoadoutData, panel._selectedEquipmentMount, weapon)
            : 1f;
        if (speed <= 0f)
            speed = 1f;
        return row == panel.WeaponProperties._reloadRateProperty ? StatChange.OfReloadRate(effects, speed) : StatChange.OfReloadTime(effects, speed);
    }

    // The rows ItemPropertiesList.BuildList has just made, each with its property. The rows of the item before come first; the
    // game destroys them at the end of the frame only.
    private static List<(ItemPropertyCardHandler Row, ItemData.EquipmentProperty Property)> ListedRows(ItemPropertiesList list, ItemData item)
    {
        var properties = item.Properties
            .Where(property => property != null && (property.PropertyTypeData.PropertyType != ItemPropertyTypeData.Type.Spacer || list.SpacerPrefab == null))
            .ToList();
        var rows = (list.ContentList != null ? list.ContentList : list.transform).Cast<Transform>()
            .Select(child => child.GetComponentInChildren<ItemPropertyCardHandler>(true))
            .Where(row => row != null)
            .ToList();
        return rows.Skip(rows.Count - properties.Count).Zip(properties, (row, property) => (row, property)).ToList();
    }

    // Widens the card's window to the left and keeps the game's left edge for the next item.
    private sealed class CardWidth : MonoBehaviour
    {
        private float _left;

        public static void Set(ItemInformationPanel panel, float extra)
        {
            var window = Window(panel);
            if (window == null)
                return;
            if (!window.TryGetComponent<CardWidth>(out var width))
            {
                if (extra == 0f)
                    return;
                width = window.gameObject.AddComponent<CardWidth>();
                width._left = window.offsetMin.x;
            }

            window.offsetMin = new Vector2(width._left - extra, window.offsetMin.y);
        }

        // The part of the panel's content that holds the property list.
        private static RectTransform? Window(ItemInformationPanel panel)
        {
            if (panel._content == null)
                return null;
            var part = panel._propertiesList.transform;
            while (part != null && part.parent != panel._content.transform)
                part = part.parent;
            return part as RectTransform;
        }
    }
}
