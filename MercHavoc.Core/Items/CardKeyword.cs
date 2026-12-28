using System.Collections.Generic;
using System.Globalization;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Items;

/// <summary>
///     A keyword an item card names for a rule of the item, with a tooltip: the id of its entry in the keyword file
///     (<see cref="CardKeywordBook" />) and the item's values of its placeholders (<see cref="CardKeywords.Placeholders" />).
/// </summary>
/// <param name="Id">The keyword's id, one of <see cref="CardKeywords.Placeholders" />.</param>
/// <param name="Values">The values of its placeholders, with their units.</param>
public sealed record CardKeyword(string Id, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>A keyword without placeholder values.</summary>
    public CardKeyword(string id) : this(id, new Dictionary<string, string>())
    {
    }
}

/// <summary>A stat row of an item card: a name and a value, and the keyword whose tooltip the name has, if any.</summary>
/// <param name="Name">The row's name.</param>
/// <param name="Value">The row's value.</param>
/// <param name="Keyword">The id of the keyword that explains the row's name, or null.</param>
/// <param name="Kind">The kind of the item's own effects the row shows, or null for a row of anything else.</param>
public sealed record StatRow(string Name, string Value, string? Keyword = null, TraitEffectKind? Kind = null);

/// <summary>A row of an item card as shown: a name and a value, and the tooltip of its name, if any.</summary>
/// <param name="Name">The row's name.</param>
/// <param name="Value">The row's value; empty for a keyword without one.</param>
/// <param name="Keyword">The texts of the keyword that explains the row's name, or null.</param>
/// <param name="IsRule">True for the row of a rule's keyword, false for a stat row.</param>
/// <param name="Kind">The kind of the item's own effects the row shows, or null for a row of anything else.</param>
public sealed record CardRow(string Name, string Value, KeywordText? Keyword = null, bool IsRule = false, TraitEffectKind? Kind = null);

/// <summary>The keywords item cards use: their ids, the placeholders each one's texts can use and the rows they explain.</summary>
public static class CardKeywords
{
    /// <summary>A module that is one per vehicle.</summary>
    public const string UniquePerVehicle = "unique-per-vehicle";

    /// <summary>A module that is one per module mount.</summary>
    public const string UniquePerMount = "unique-per-mount";

    /// <summary>A weapon's autoloader (<see cref="WeaponAutoloader" />).</summary>
    public const string Autoloader = "autoloader";

    /// <summary>A weapon that jams (<see cref="WeaponJam" />).</summary>
    public const string Jams = "jams";

    /// <summary>A weapon that overheats (<see cref="WeaponHeat" />).</summary>
    public const string Overheats = "overheats";

    /// <summary>The name of a recharge ability row.</summary>
    public const string Recharge = "recharge";

    /// <summary>The name of a recharge delay ability row.</summary>
    public const string RechargeDelay = "recharge-delay";

    /// <summary>The name of a shield delay ability row.</summary>
    public const string ShieldDelay = "shield-delay";

    /// <summary>Every keyword id, with the placeholders its texts can use.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Placeholders = new Dictionary<string, IReadOnlyList<string>>
    {
        [UniquePerVehicle] = [],
        [UniquePerMount] = [],
        [Autoloader] = ["delay"],
        [Jams] = ["chance", "clear"],
        [Overheats] = ["shots", "cool"],
        [Recharge] = [],
        [RechargeDelay] = [],
        [ShieldDelay] = []
    };

    /// <summary>The keyword that explains the row of effect kind <paramref name="kind" />, or null for none.</summary>
    public static string? OfKind(TraitEffectKind kind) => kind switch
    {
        TraitEffectKind.Recharge => Recharge,
        TraitEffectKind.RechargeDelay => RechargeDelay,
        TraitEffectKind.ShieldDelay => ShieldDelay,
        _ => null
    };

    /// <summary><paramref name="seconds" /> for a placeholder: "0.5 s".</summary>
    internal static string Seconds(double seconds) => $"{Number(seconds)} s";

    /// <summary>A number with at most two decimals.</summary>
    internal static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
