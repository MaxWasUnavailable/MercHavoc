using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Derived;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     Content derived for the installed JSON-modded chassis that content doesn't cover (<see cref="DerivedUnits" />),
///     used only when the config setting <c>[Content] UseModdedUnits</c> is on (read at startup, default off). Then the
///     generated stock variants join <see cref="UnitVariants.Current" />, so the market sells them and their chassis, and
///     <see cref="Drawable" /> lists the entries a faction catalogue may draw from. The entries are rebuilt when the
///     installed mods change.
/// </summary>
internal static class ModdedUnits
{
    private static ConfigEntry<bool>? _enabled;
    private static VariantBook? _for;
    private static VariantBook? _extended;
    private static IReadOnlyList<DerivedEntry> _entries = [];

    /// <summary>True if the derived entries are in use.</summary>
    public static bool Enabled => _enabled?.Value ?? false;

    internal static void Initialize(ILogger logger, ConfigFile config)
    {
        _enabled = config.Bind("Content", "UseModdedUnits", false,
            "Derives a tier, roles, a threat, a price and a stock build for installed modded chassis that no variant file covers, " +
            "and puts them on the market and in the units that faction catalogues may draw. Read at startup.");
        ModRefresh.Refreshed += () =>
        {
            _for = null;
            _extended = null;
            _entries = [];
        };
        logger.Info($"Modded units: {(Enabled ? "on" : "off")}");
    }

    /// <summary>
    ///     The derived entries of every installed modded chassis against the variants <paramref name="explicitVariants" /> of
    ///     the content files, whether the setting is on or not; null while prices aren't available.
    /// </summary>
    public static IReadOnlyList<DerivedEntry>? Entries(VariantBook explicitVariants)
    {
        if (OutfitMarket.Pricing() is not { } pricing || GameContent.Catalog() is not { Count: > 0 } content)
            return null;
        return DerivedUnits.Build(GameContent.ModdedChassis(), content, item => pricing.Find(item)?.Price, explicitVariants);
    }

    /// <summary>
    ///     The entries a faction catalogue may draw by their stock variant's id: those with a stock variant, none while the
    ///     setting is off or the prices aren't available. A chassis that variants of the content files cover has no stock
    ///     variant; the catalogue draws those variants through its own entries.
    /// </summary>
    public static IReadOnlyList<DerivedEntry> Drawable
    {
        get
        {
            if (!Enabled)
                return [];
            Extend(UnitVariants.Explicit);
            return _entries.Where(entry => entry.Stock != null).ToList();
        }
    }

    /// <summary><paramref name="explicitVariants" /> with the stock variants of the derived entries added, when the setting is on.</summary>
    public static VariantBook Extend(VariantBook explicitVariants)
    {
        if (!Enabled)
            return explicitVariants;
        if (_for == explicitVariants && _extended != null)
            return _extended;
        if (Entries(explicitVariants) is not { } entries)
            return explicitVariants;

        _for = explicitVariants;
        _entries = entries;
        return _extended = new VariantBook(explicitVariants.All.Concat(entries.Where(entry => entry.Stock != null).Select(entry => entry.Stock!)),
            explicitVariants.Errors, explicitVariants.Skipped, explicitVariants.Notes);
    }
}
