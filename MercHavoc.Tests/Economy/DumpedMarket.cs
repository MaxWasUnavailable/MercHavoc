using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Items;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Items;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Economy;

/// <summary>
///     The market of a <c>dump-items</c> output (the DevTools command's <c>items.json</c>, dumped from the main menu so it
///     holds research costs) at the shipped market and stock rules, with the shipped item variants and variants. It leaves out the
///     items the game mode keeps off its market: support items (equipment of a type no chassis's weapon mount takes) and modded items
///     no market variant requires.
/// </summary>
internal static class DumpedMarket
{
    /// <summary>The environment variable holding the path of the dump-items output.</summary>
    public const string Variable = "MERCHAVOC_ITEMS_DUMP";

    /// <summary>The dump-items path from <see cref="Variable" />, or null when it isn't set.</summary>
    public static string? PathFromEnvironment() => Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } path ? path : null;

    /// <summary>
    ///     The market of the dump at <paramref name="path" />, selling the market variants of <paramref name="variants" />,
    ///     with the stocks of the <paramref name="factions" /> that have one.
    /// </summary>
    public static Market Open(string path, VariantBook variants, IEnumerable<Faction>? factions = null)
    {
        var file = MarketFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "market.json")));
        var items = ((JArray)JObject.Parse(File.ReadAllText(path))["items"]!).Cast<JObject>().ToList();
        return new Market(Bases(items, variants.OptedIn(VariantAvailability.Market)), file.Rules!, variants.In(VariantAvailability.Market),
            ItemVariantBook.Parse(ItemVariantFixtures.ShippedFiles("item-variants")).All, file.Stock, null, factions);
    }

    private static IEnumerable<PriceBasis> Bases(IReadOnlyList<JObject> items, IReadOnlyCollection<string> optedIn)
    {
        var weaponTypes = items
            .SelectMany(item => item["vehicle"]?["weaponMounts"] as JArray ?? [])
            .SelectMany(mount => mount["allowedTypes"] as JArray ?? [])
            .Select(type => (string)type!)
            .ToHashSet();
        foreach (var item in items)
        {
            var guid = (string?)item["guid"] ?? "";
            var type = (string?)item["type"] ?? "";
            if (guid == "" || !Enum.TryParse<ContentKind>((string?)item["category"], out var kind) ||
                (kind == ContentKind.Equipment && type != "" && !weaponTypes.Contains(type)) ||
                ((bool?)item["isModded"] == true && !optedIn.Contains(guid, StringComparer.OrdinalIgnoreCase)))
                continue;
            var costs = (item["research"] as JArray ?? [])
                .Select(note => (IReadOnlyList<ResourceAmount>)(note["cost"] as JArray ?? [])
                    .Select(cost => new ResourceAmount((string?)cost["resource"] ?? "", (int)cost["amount"]!))
                    .ToList())
                .ToList();
            yield return new PriceBasis(guid, (string?)item["itemName"] ?? guid, kind, costs, type);
        }
    }
}
