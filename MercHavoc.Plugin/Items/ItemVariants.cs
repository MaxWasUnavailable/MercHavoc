using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Items;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using UnityEngine.Localization;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     The item variants in play. Each one of the content files (<see cref="ItemVariantContent" />) that checks out against
///     the game's own items gets a runtime copy of its base item's data under its key, named after it, with its trait
///     effects (<see cref="WeaponTraits" />, <see cref="ModuleTraits" />) and a stat row per trait; a weapon's copy has a
///     prefab of its own (<see cref="WeaponTemplates" />). The base item never changes. Copies live for the session and are
///     registered with <see cref="ItemCopies" />; <see cref="GameItems" /> finds them by key, while the game's own item
///     lists never hold them. An item variant without a copy isn't in play: content naming its key fails its check.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(ItemData), nameof(ItemData.LocalizedNameString))]
[RequiresMember(typeof(ItemData), nameof(ItemData.ItemPrefab))]
[RequiresMember(typeof(ItemData), nameof(ItemData.Properties))]
[RequiresMember(typeof(ItemPropertyTypeData), nameof(ItemPropertyTypeData.PropertyType))]
internal static class ItemVariants
{
    /// <summary>The self-check feature of item variants.</summary>
    public const string FeatureName = "Item variants";

    private static readonly List<ItemVariant> InPlay = [];
    private static readonly List<ItemData> InPlayCopies = [];
    private static readonly List<string> FoundProblems = [];
    private static ILogger _logger = null!;
    private static ItemPropertyTypeData? _traitRow;
    private static bool _built;

    /// <summary>The item variants with a copy, in load order; none until the game's items are loaded.</summary>
    public static IReadOnlyList<ItemVariant> All => InPlay;

    /// <summary>The copies of <see cref="All" />, in the same order.</summary>
    public static IReadOnlyList<ItemData> Copies => InPlayCopies;

    /// <summary>The problems found checking and copying the item variants; one with problems is left out.</summary>
    public static IReadOnlyList<string> Problems => FoundProblems;

    /// <summary>False when the game lacks members the copies need; no item variant is in play then.</summary>
    public static bool IsEnabled => Features.IsEnabled(typeof(ItemVariants));

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!IsEnabled)
            logger.Warn($"Feature '{FeatureName}' is disabled; no item variant is in play");
    }

    /// <summary>
    ///     Copies the item variants from <paramref name="items" />, the game's loaded items, once there are any; does nothing
    ///     after that.
    /// </summary>
    public static void Build(IReadOnlyCollection<ItemData> items)
    {
        if (_built || items.Count == 0 || !IsEnabled)
            return;
        _built = true;

        try
        {
            var byGuid = items.Where(GameContent.IsVanilla).ToDictionary(item => item.UnlockGuid, StringComparer.OrdinalIgnoreCase);
            var isSupport = GameContent.SupportTest(items);
            var book = ItemVariantContent.Parsed.Checked(GameContent.Catalog(byGuid.Values), TraitContent.Book, guid => isSupport(byGuid[guid]));
            FoundProblems.AddRange(book.Errors);
            foreach (var itemVariant in book.All)
                if (Copy(itemVariant, byGuid[itemVariant.Item]) is { } copy)
                {
                    InPlay.Add(itemVariant);
                    InPlayCopies.Add(copy);
                }
        }
        catch (Exception e)
        {
            _logger.Error("Could not check the item variants against the game's items", e);
        }

        foreach (var problem in FoundProblems)
            _logger.Error($"{ItemVariantContent.FolderName}: {problem}");
        _logger.Info($"{InPlay.Count} of {ItemVariantContent.Parsed.All.Count} item variant(s) in play");
    }

    // The copy of baseItem for itemVariant; null, with the problem noted, if it can't be made or an effect changes nothing.
    private static ItemData? Copy(ItemVariant itemVariant, ItemData baseItem)
    {
        var copy = Object.Instantiate(baseItem);
        GameObject? template = null;
        try
        {
            copy.name = $"{baseItem.name} (MercHavoc {itemVariant.Id})";
            copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
            copy.UnlockGuid = itemVariant.Key;
            copy.ItemName = itemVariant.Name;
            copy.LocalizedNameString = new LocalizedString();
            copy.Properties = (copy.Properties ?? [])
                .Concat(itemVariant.Traits.Select(trait => new ItemData.EquipmentProperty { PropertyTypeData = TraitRow, Name = trait.Name, Value = trait.Summary }))
                .ToList();

            var unchanged = Apply().ToList();
            if (unchanged.Count == 0)
            {
                ItemCopies.Add(copy);
                return copy;
            }

            FoundProblems.Add($"Item variant '{itemVariant.Id}': {string.Join(", ", unchanged.Select(kind => kind.Name()))} changes nothing on {GameItems.DisplayName(baseItem)}");
        }
        catch (Exception e)
        {
            FoundProblems.Add($"Item variant '{itemVariant.Id}': could not copy {GameItems.DisplayName(baseItem)}: {e.Message}");
        }

        if (template != null)
            Object.Destroy(template);
        Object.Destroy(copy);
        return null;

        IEnumerable<TraitEffectKind> Apply()
        {
            switch (copy)
            {
                case EquipmentItemData weapon:
                    copy.ItemPrefab = template = WeaponTemplates.Create(baseItem.ItemPrefab);
                    return WeaponTraits.Apply(weapon, template, itemVariant.Traits);
                case ModuleItemData module:
                    return ModuleTraits.Apply(module, itemVariant.Traits);
                default:
                    throw new InvalidOperationException($"a {baseItem.Category} item has no variants");
            }
        }
    }

    private static ItemPropertyTypeData TraitRow
    {
        get
        {
            if (_traitRow != null)
                return _traitRow;
            _traitRow = ScriptableObject.CreateInstance<ItemPropertyTypeData>();
            _traitRow.name = "MercHavoc item trait";
            _traitRow.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _traitRow.PropertyType = ItemPropertyTypeData.Type.Property;
            return _traitRow;
        }
    }
}
