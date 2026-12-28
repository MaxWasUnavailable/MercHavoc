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
///     the game's own items gets a runtime copy of its base item's data under its key, named after it, with a module's own
///     settings, its effects and those of its traits (<see cref="WeaponEffects" />, <see cref="ModuleEffects" />), a weapon's autoloader
///     (<see cref="WeaponEffects.Autoload" />) and faults (<see cref="FaultyWeapon" />), its
///     card keywords and stat rows (<see cref="CardKeywordLines" />) and its own damage (<see cref="DamageRows" />); a
///     weapon's copy has a prefab of its own (<see cref="WeaponTemplates" />). The base item never changes. Copies live for the session and are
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
    private static ItemPropertyTypeData? _statRow;
    private static bool _built;

    /// <summary>The item variants with a copy, in load order; none while the game's items aren't loaded.</summary>
    public static IReadOnlyList<ItemVariant> All => Built(InPlay);

    /// <summary>The copies of <see cref="All" />, in the same order.</summary>
    public static IReadOnlyList<ItemData> Copies => Built(InPlayCopies);

    /// <summary>The item variant <paramref name="item" /> is the copy of, or null for one of the game's own items.</summary>
    public static ItemVariant? Of(ItemData item)
    {
        var index = InPlayCopies.IndexOf(item);
        return index < 0 ? null : InPlay[index];
    }

    /// <summary>The problems found checking and copying the item variants; one with problems is left out.</summary>
    public static IReadOnlyList<string> Problems => Built(FoundProblems);

    /// <summary>False when the game lacks members the copies need; no item variant is in play then.</summary>
    public static bool IsEnabled => Features.IsEnabled(typeof(ItemVariants));

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!IsEnabled)
            logger.Warn($"Feature '{FeatureName}' is disabled; no item variant is in play");
    }

    /// <summary>
    ///     The item variants' copies, made from <paramref name="items" />, the loaded items in the game's item list, the first
    ///     time there are any. The list is the same in every scene, unlike the other items a scene loads. For
    ///     <see cref="GameItems" />, whose lookup makes the copies; everything else reads <see cref="Copies" />.
    /// </summary>
    internal static IReadOnlyList<ItemData> Build(IReadOnlyCollection<ItemData> items)
    {
        if (_built || items.Count == 0 || !IsEnabled)
            return InPlayCopies;
        _built = true;

        try
        {
            var byGuid = items.Where(GameContent.IsVanilla).ToDictionary(item => item.UnlockGuid, StringComparer.OrdinalIgnoreCase);
            var isSupport = GameContent.SupportTest(items);
            var book = ItemVariantContent.Parsed.Checked(GameContent.Catalog(byGuid.Values), TraitContent.Book, guid => isSupport(byGuid[guid]));
            FoundProblems.AddRange(book.Errors);
            foreach (var itemVariant in book.All)
            {
                var copy = Copy(itemVariant, byGuid[itemVariant.Item]);
                if (copy == null)
                    continue;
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
        return InPlayCopies;
    }

    // The list, after an item lookup, which makes the copies.
    private static IReadOnlyList<T> Built<T>(IReadOnlyList<T> list)
    {
        GameItems.Load();
        return list;
    }

    // The copy of baseItem for itemVariant; null, with the problem noted, if it can't be made or has an effect or fault that doesn't fit its base item.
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
                .Concat(CardKeywordLines.Properties(itemVariant, StatRow))
                .ToList();

            var problems = Apply().ToList();
            if (problems.Count == 0)
            {
                DamageRows.Scale(copy, baseItem, itemVariant.AllEffects, _logger);
                ItemCopies.Add(copy);
                return copy;
            }

            FoundProblems.AddRange(problems.Select(problem => $"Item variant '{itemVariant.Id}' of {GameItems.DisplayName(baseItem)}: {problem}"));
        }
        catch (Exception e)
        {
            FoundProblems.Add($"Item variant '{itemVariant.Id}': could not copy {GameItems.DisplayName(baseItem)}: {e.Message}");
        }

        if (template != null)
            WeaponTemplates.Destroy(template);
        Object.Destroy(copy);
        return null;

        IEnumerable<string> Apply()
        {
            switch (copy)
            {
                case EquipmentItemData weapon:
                    copy.ItemPrefab = template = WeaponTemplates.Create(baseItem.ItemPrefab);
                    return WeaponEffects.Apply(weapon, template, itemVariant.AllEffects).Concat(WeaponEffects.Autoload(template, itemVariant.Autoloader))
                        .Concat(FaultyWeapon.Apply(template, itemVariant.Faults));
                case ModuleItemData module:
                    return ModuleEffects.Set(module, itemVariant.Module).Concat(ModuleEffects.Apply(module, itemVariant.AllEffects)).ToList();
                default:
                    throw new InvalidOperationException($"a {baseItem.Category} item has no variants");
            }
        }
    }

    private static ItemPropertyTypeData StatRow
    {
        get
        {
            if (_statRow == null)
                _statRow = CardKeywordLines.NewType("MercHavoc item stat");
            return _statRow;
        }
    }
}
