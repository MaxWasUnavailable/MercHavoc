using System;

namespace MercHavoc.Core.Items;

/// <summary>The keys of item variants, <c>item:&lt;id&gt;</c>, which stand where an item's identifier does.</summary>
public static class ItemKey
{
    /// <summary>The prefix of an item variant's key.</summary>
    public const string Prefix = "item:";

    /// <summary>The key of the item variant <paramref name="id" />.</summary>
    public static string Of(string id) => Prefix + id;

    /// <summary>True if <paramref name="item" /> is the key of an item variant.</summary>
    public static bool IsKey(string? item) => item != null && item.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
}
