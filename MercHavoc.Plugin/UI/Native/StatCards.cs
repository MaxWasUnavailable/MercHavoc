using System.Globalization;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.UnitBay;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The rows of a <see cref="HoverCard" />, by what it shows: an item with the game's stat rows, a chassis piece with
///     its build's traits and its chassis's stat rows, a unit or a variant with its stats as fitted, its loadout and its
///     traits. Traits show by name and effects, without their descriptions.
/// </summary>
internal static class StatCards
{
    /// <summary>Attaches the card of <paramref name="item" /> to <paramref name="tile" />; nothing for an item the game lacks.</summary>
    public static void OfItem(NativeTile tile, GameItems items, string item)
    {
        if (items.Find(item) is { } data)
            HoverCard.Attach(tile.GameObject, items.Name(item), card => Item(card, data, items.Name(item)));
    }

    /// <summary>Attaches the card of the chassis piece <paramref name="piece" />, named <paramref name="name" />, to <paramref name="tile" />.</summary>
    public static void OfPiece(NativeTile tile, GameItems items, ChassisBuilds builds, ChassisPiece piece, string name) =>
        HoverCard.Attach(tile.GameObject, name, card => Piece(card, items, builds, piece, name));

    /// <summary>Attaches the card of <paramref name="unit" /> to <paramref name="tile" />.</summary>
    public static void OfUnit(NativeTile tile, Company company, UnitInstance unit, GameItems items) =>
        HoverCard.Attach(tile.GameObject, unit.ToString(), card => Unit(card, company, unit, items));

    /// <summary>Attaches the card of <paramref name="variant" /> to <paramref name="tile" />.</summary>
    public static void OfVariant(NativeTile tile, Variant variant, GameItems items) =>
        HoverCard.Attach(tile.GameObject, variant.Name, card => Variant(card, variant, items));

    /// <summary>The item's name and the game's stat rows (<see cref="NativeWidgets.ItemProperties" />).</summary>
    public static void Item(Transform card, ItemData item, string name)
    {
        NativeWidgets.Header(card, name);
        NativeWidgets.ItemProperties(card, item);
    }

    /// <summary>
    ///     The piece's name, the traits of its variant, and the stat rows of the chassis it builds: the variant's vehicle
    ///     data where its mounts or traits change it (<see cref="UnitVehicles" />).
    /// </summary>
    public static void Piece(Transform card, GameItems items, ChassisBuilds builds, ChassisPiece piece, string name)
    {
        NativeWidgets.Header(card, name);
        var variant = builds.VariantOf(piece);
        if (variant != null)
            UnitDetail.Traits(card, variant.Changes.Traits, false);
        if (items.Find(piece.Chassis) is not { } chassis)
            return;
        NativeWidgets.SubHeader(card, items.Name(piece.Chassis));
        NativeWidgets.ItemProperties(card, variant != null && chassis is VehicleItemData vehicle ? UnitVehicles.For(variant, vehicle) : chassis);
    }

    /// <summary>
    ///     The unit's label, "Can't deploy" when <paramref name="refused" />, its warning, chassis, condition, state, its
    ///     <paramref name="threat" /> when given, its stats as fitted (<see cref="UnitStats" />), its loadout and its
    ///     traits, in the Unit Bay detail's rows.
    /// </summary>
    public static void Unit(Transform card, Company company, UnitInstance unit, GameItems items, bool refused = false, string? threat = null)
    {
        NativeWidgets.Header(card, NativeWidgets.UnitLabel(unit));
        if (refused)
            NativeWidgets.Label(card, "Can't deploy", NativeWidgets.RefusalColor);
        if (UnitDetail.Warning(unit) is { } warning)
            NativeWidgets.Label(card, warning, NativeWidgets.RefusalColor);

        NativeWidgets.PropertyRow(card, "Chassis", items.Name(unit.Chassis));
        UnitDetail.ConditionRow(card, unit);
        var state = company.StateOf(unit);
        UnitDetail.Row(card, "State", MercText.State(state), refused || state.Readiness == UnitReadiness.Wreck);
        if (threat != null)
            NativeWidgets.PropertyRow(card, "Threat", threat);

        Stats(card, UnitStats.Of(unit, items));
        UnitDetail.Loadout(card, unit.Loadout, unit.Chassis, unit.Changes, items);
        UnitDetail.Traits(card, unit.Changes.Traits, false);
    }

    /// <summary>The variant's name, chassis, stats as fitted (<see cref="UnitStats" />), loadout and traits.</summary>
    public static void Variant(Transform card, Variant variant, GameItems items)
    {
        NativeWidgets.Header(card, variant.Name);
        NativeWidgets.PropertyRow(card, "Chassis", items.Name(variant.Chassis));
        Stats(card, UnitStats.Of(variant, items));
        UnitDetail.Loadout(card, variant.Loadout, variant.Chassis, variant.Changes, items);
        UnitDetail.Traits(card, variant.Changes.Traits, false);
    }

    private static void Stats(Transform card, UnitStats? stats)
    {
        if (stats == null)
            return;
        NativeWidgets.SubHeader(card, "Stats");
        NativeWidgets.PropertyRow(card, "Health", stats.Health.ToString(CultureInfo.InvariantCulture));
        if (stats.Armor > 0f)
            NativeWidgets.PropertyRow(card, "Armor", stats.Armor.ToString("0.#", CultureInfo.InvariantCulture));
        if (stats.Shield > 0f)
            NativeWidgets.PropertyRow(card, "Shield", stats.Shield.ToString("0.#", CultureInfo.InvariantCulture));
        NativeWidgets.PropertyRow(card, "Top Speed", $"{stats.Speed.ToString("0.0", CultureInfo.InvariantCulture)} km/h");
    }
}
