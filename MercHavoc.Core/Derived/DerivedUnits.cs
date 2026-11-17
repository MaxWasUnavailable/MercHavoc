using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Variants;

namespace MercHavoc.Core.Derived;

/// <summary>The content derived for one modded chassis.</summary>
/// <param name="Chassis">The chassis's stats.</param>
/// <param name="Tier">Its tier (<see cref="DerivedRules.Tier" />).</param>
/// <param name="Roles">Its roles (<see cref="DerivedRules.Roles" />).</param>
/// <param name="Threat">Its threat: its stock variant's price, or the chassis's, over <see cref="DerivedRules.PricePerThreat" />.</param>
/// <param name="ChassisPrice">The market price of the bare chassis; null if the market can't price it.</param>
/// <param name="Stock">Its generated stock variant, checked; null if explicit variants cover the chassis or none could be built.</param>
/// <param name="StockPrice">The price of the stock variant, the chassis and its items.</param>
/// <param name="OverriddenBy">The ids of the explicit variants built on the chassis; they replace the derived stock variant.</param>
/// <param name="Problems">Why no stock variant was built.</param>
public sealed record DerivedEntry(
    ChassisProfile Chassis,
    int Tier,
    IReadOnlyList<string> Roles,
    int Threat,
    int? ChassisPrice,
    int? StockPrice,
    Variant? Stock,
    IReadOnlyList<string> OverriddenBy,
    IReadOnlyList<string> Problems)
{
    /// <summary>True if explicit variants cover the chassis, so the derived stock variant isn't built.</summary>
    public bool IsOverridden => OverriddenBy.Count > 0;

    /// <summary>
    ///     The catalogue unit a faction that draws modded units fields it as (<see cref="Faction.DrawsModdedUnits" />): its
    ///     stock variant, with its tier, roles and threat; null without a stock variant.
    /// </summary>
    public CatalogueUnit? AsCatalogueUnit() =>
        Stock == null ? null : new CatalogueUnit(Stock.Id, ForceUnit.OfVariant(Stock.Id), 1, Tier, Roles, Threat, Requires: Stock.Requires);
}

/// <summary>
///     Derived content for the modded chassis that content doesn't cover: a tier, roles, a threat, a price and a stock
///     variant each. A chassis that has an explicit variant is covered; it gets no stock variant, and its explicit entries
///     decide what the market and the catalogues field.
/// </summary>
public static class DerivedUnits
{
    /// <summary>The id of the stock variant of the chassis <paramref name="guid" />.</summary>
    public static string StockId(string guid)
    {
        var id = guid.StartsWith("mod:", StringComparison.OrdinalIgnoreCase) ? guid[4..] : guid;
        return "stock-" + Regex.Replace(id.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
    }

    /// <summary>
    ///     The entries for <paramref name="chassis" />, in the order given. <paramref name="content" /> holds the items
    ///     (the stock builds use its vanilla ones) and <paramref name="price" /> gives an item's market price, or null if it
    ///     isn't traded. <paramref name="explicitVariants" /> is the checked variant book of the content files.
    /// </summary>
    public static IReadOnlyList<DerivedEntry> Build(IEnumerable<ChassisProfile> chassis, ContentCatalog content, Func<string, int?> price,
        VariantBook explicitVariants)
    {
        var items = content.Items
            .Where(item => !item.Modded && item.Kind is ContentKind.Equipment or ContentKind.Module)
            .Select(item => (item, price: price(item.Guid)))
            .Where(priced => priced.price > 0)
            .Select(priced => new StockItem(priced.item, priced.price!.Value))
            .ToList();
        return chassis.Select(profile => Entry(profile, content, price, explicitVariants, items)).ToList();
    }

    private static DerivedEntry Entry(ChassisProfile profile, ContentCatalog content, Func<string, int?> price, VariantBook explicitVariants,
        IReadOnlyList<StockItem> items)
    {
        var covering = explicitVariants.All.Where(variant => string.Equals(variant.Chassis, profile.Guid, StringComparison.OrdinalIgnoreCase))
            .Select(variant => variant.Id).ToList();
        var chassisPrice = price(profile.Guid) is > 0 and var traded ? traded : (int?)null;
        Variant? stock = null;
        int? stockPrice = null;
        var problems = new List<string>();
        if (covering.Count == 0 && chassisPrice != null)
        {
            var loadout = StockBuild.Generate(profile.Mounts, items);
            var variant = new Variant(DerivedUnits.StockId(profile.Guid), $"{profile.Name} Stock", null, profile.Guid, loadout, [VariantAvailability.Market],
                Requires: [profile.Guid]);
            stock = variant.Checked(content.Allowing(variant.Requires), TraitBook.Empty, out var found);
            problems.AddRange(found);
            stockPrice = stock == null ? null : loadout.Items.Aggregate(chassisPrice.Value, (sum, item) => sum + price(item).GetValueOrDefault());
        }
        else if (covering.Count == 0)
            problems.Add("the market doesn't trade the chassis");

        return new DerivedEntry(profile, DerivedRules.Tier(profile.Pool), DerivedRules.Roles(profile), DerivedRules.Threat(stockPrice ?? chassisPrice ?? 0),
            chassisPrice, stockPrice, stock, covering, problems);
    }
}
