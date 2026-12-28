using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Items;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using MercHavoc.Plugin.Items;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.Keywords;
using MercHavoc.Plugin.UI.Native.UnitBay;
using MercHavoc.Plugin.Units;
using UnityEngine;
using ModifierType = VehicleModifier.VehicleModifierType;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The rows of an item, a chassis, a chassis piece, a build or a unit, on its <see cref="HoverCard" /> and in the detail
///     columns alike, in one order: what it is, Properties, an item's own parts (Damage), Special, Loadout, Traits. A part
///     without rows is left out. What moves shows its numbers as fitted (<see cref="UnitStats" />). A detail column, which the
///     pointer can reach, also names a unit's variant and locked items and explains its traits under the pointer.
/// </summary>
internal static class StatCards
{
    // A chassis's special stats, in the game's order.
    private static readonly (ModifierType Type, Func<ItemInformationPanel, ItemPropertyCardHandler> Row, Func<float, string> Text)[] Specials =
    [
        (ModifierType.IntegratedAPS, panel => panel.VehicleProperties._specialIntegratedAPSProperty, Plain),
        (ModifierType.IntegratedTurret, panel => panel.VehicleProperties._specialIntegratedTurretProperty, Plain),
        (ModifierType.DozerBlades, panel => panel.VehicleProperties._specialDozerBladesProperty, Plain),
        (ModifierType.AblativeArmor, panel => panel.VehicleProperties._specialAblativeArmorProperty, Plain),
        (ModifierType.RearmSpeed, panel => panel.VehicleProperties._specialRearmSpeedProperty, Percent),
        (ModifierType.ReloadSpeed, panel => panel.ModuleProperties._reloadProperty, Percent),
        (ModifierType.RadarRange, panel => panel.VehicleProperties._radarRangeProperty, Signed)
    ];

    /// <summary>Attaches the card of <paramref name="item" /> to <paramref name="tile" />; nothing for an item the game lacks.</summary>
    public static void OfItem(NativeTile tile, GameItems items, string item)
    {
        if (items.Find(item) is { } data)
            HoverCard.Attach(tile.GameObject, items.Name(item), card =>
            {
                NativeWidgets.Header(card, items.Name(item));
                Item(card, data, items);
            });
    }

    /// <summary>Attaches the card of the chassis piece <paramref name="piece" />, named <paramref name="name" />, to <paramref name="tile" />.</summary>
    public static void OfPiece(NativeTile tile, Company company, GameItems items, ChassisBuilds builds, ChassisPiece piece, string name) =>
        HoverCard.Attach(tile.GameObject, name, card =>
        {
            NativeWidgets.Header(card, name);
            Piece(card, company, items, builds, piece);
        });

    /// <summary>
    ///     Attaches the card of <paramref name="unit" /> to <paramref name="tile" />, with its warning, "Can't deploy" when
    ///     <paramref name="refused" /> and its <paramref name="threat" /> when given.
    /// </summary>
    public static void OfUnit(NativeTile tile, Company company, UnitInstance unit, GameItems items, bool refused = false, string? threat = null) =>
        HoverCard.Attach(tile.GameObject, unit.ToString(), card =>
        {
            NativeWidgets.Header(card, NativeWidgets.UnitLabel(unit));
            if (refused)
                NativeWidgets.Label(card, "Can't deploy", NativeWidgets.RefusalColor);
            if (UnitDetail.Warning(unit) is { } warning)
                NativeWidgets.Label(card, warning, NativeWidgets.RefusalColor);
            Unit(card, company, unit, items, refused, threat);
        });

    /// <summary>Attaches the card of <paramref name="variant" /> to <paramref name="tile" />.</summary>
    public static void OfVariant(NativeTile tile, Variant variant, GameItems items) =>
        HoverCard.Attach(tile.GameObject, variant.Name, card =>
        {
            NativeWidgets.Header(card, variant.Name);
            Build(card, variant, items);
        });

    /// <summary>Adds the rows of <paramref name="item" />: a weapon's or module's stats with its item variant's changes, or an empty chassis.</summary>
    public static void Item(Transform table, ItemData item, GameItems items)
    {
        if (item is VehicleItemData chassis)
        {
            StatTable.Rows(table, GameStatPanel.TypeOf(chassis));
            Fitted(table, chassis, chassis, UnitLoadout.Empty, [], items);
            return;
        }

        var sheet = GameStatPanel.Of(item);
        StatTable.Rows(table, sheet.Identity);
        foreach (var (title, rows) in sheet.Parts)
            StatTable.Part(table, title, rows);
        if (ItemVariants.Of(item) is not { } variant)
            return;

        var special = variant.SpecialRows(CardKeywordLines.Book, sheet.Shown);
        StatTable.Part(table, "Special", special.Select(row => new TableRow(row.Name, row.Value, tooltip: row.Keyword)).ToList());
        Traits(table, variant.Traits);
        if (HoverCard.IsOn(table))
            KeywordStack.Show((RectTransform)table, special.Where(row => row.IsRule).Select(row => row.Keyword!).ToList());
    }

    /// <summary>Adds the rows of <paramref name="piece" />: the pieces held of a full set, and the unit that set builds, with only its locked items fitted.</summary>
    public static void Piece(Transform table, Company company, GameItems items, ChassisBuilds builds, ChassisPiece piece)
    {
        if (items.Find(piece.Chassis) is not VehicleItemData chassis)
            return;
        var variant = builds.VariantOf(piece);
        var held = company.ChassisPieces.Count(piece);
        StatTable.Rows(table, GameStatPanel.TypeOf(chassis));
        StatTable.Rows(table, Chassis(items.Name(piece.Chassis), builds.NameOf(piece)));
        StatTable.Rows(table, [new TableRow("Pieces", UnitAssembly.Needed(piece) is { } needed ? $"{held} of {needed}" : held.ToString(CultureInfo.InvariantCulture))]);
        Fitted(table, chassis, variant == null ? chassis : UnitVehicles.For(variant, chassis), variant?.Changes.Locked ?? UnitLoadout.Empty,
            variant?.Changes.Traits ?? [], items);
    }

    /// <summary>Adds the rows of a unit built as <paramref name="variant" />.</summary>
    public static void Build(Transform table, Variant variant, GameItems items)
    {
        if (items.Find(variant.Chassis) is not VehicleItemData chassis)
            return;
        StatTable.Rows(table, GameStatPanel.TypeOf(chassis));
        StatTable.Rows(table, Chassis(items.Name(variant.Chassis), variant.Name));
        Fitted(table, chassis, UnitVehicles.For(variant, chassis), variant.Loadout, variant.Changes.Traits, items);
    }

    /// <summary>
    ///     Adds the rows of <paramref name="unit" />, its state in the colour of a refusal when it is a wreck or
    ///     <paramref name="refused" />, and its <paramref name="threat" /> when given.
    /// </summary>
    public static void Unit(Transform table, Company company, UnitInstance unit, GameItems items, bool refused = false, string? threat = null)
    {
        var chassis = items.Find(unit.Chassis) as VehicleItemData;
        if (chassis != null)
            StatTable.Rows(table, GameStatPanel.TypeOf(chassis));
        StatTable.Rows(table, Chassis(items.Name(unit.Chassis), unit.Name));
        if (!HoverCard.IsOn(table))
            StatTable.Rows(table, Origin(unit, items));

        var state = company.StateOf(unit);
        StatTable.Rows(table,
        [
            new TableRow("Condition", $"{unit.ConditionPercent}%", color: SectionHud.ColorOf(DamageShades.Of(unit.Condition))),
            new TableRow("State", MercText.State(state), color: refused || state.Readiness == UnitReadiness.Wreck ? NativeWidgets.RefusalColor : null)
        ]);
        if (threat != null)
            StatTable.Rows(table, [new TableRow("Threat", threat)]);
        if (chassis != null)
            Fitted(table, chassis, UnitVehicles.For(unit, chassis), unit.Loadout, unit.Changes.Traits, items);
    }

    // The chassis's row, unless the title says it.
    private static IEnumerable<TableRow> Chassis(string chassis, string title) => chassis == title ? [] : [new TableRow("Chassis", chassis)];

    // The variant a unit was built as, unless its name says it, and the items locked on its mounts.
    private static IEnumerable<TableRow> Origin(UnitInstance unit, GameItems items)
    {
        if (unit.Variant != null && (UnitVariants.Current.Find(unit.Variant)?.Name ?? unit.Variant) is var variant && variant != unit.Name)
            yield return new TableRow("Variant", variant);
        var locked = unit.Changes.Locked.Items.Select(items.Name).ToList();
        if (locked.Count > 0)
            yield return new TableRow("Locked", string.Join(", ", locked));
    }

    // The parts of a chassis, on its own vehicle data, with a loadout and traits.
    private static void Fitted(Transform table, VehicleItemData chassis, VehicleItemData vehicle, UnitLoadout loadout, IReadOnlyList<Trait> traits, GameItems items)
    {
        if (UnitStats.Of(chassis, vehicle, loadout, traits, items) is { } stats)
        {
            StatTable.Part(table, "Properties", Numbers(stats).ToList());
            StatTable.Part(table, "Special", Specials.Where(special => stats.Modifier(special.Type) != 0f)
                .Select(special => GameStatPanel.Stat(special.Row, special.Text(stats.Modifier(special.Type)))).ToList());
        }

        StatTable.Part(table, "Loadout", Loadout(vehicle, loadout, items).ToList());
        Traits(table, traits);
    }

    private static IEnumerable<TableRow> Numbers(UnitStats stats)
    {
        yield return GameStatPanel.Stat(panel => panel.VehicleProperties._healthProperty, stats.Health.ToString(CultureInfo.InvariantCulture));
        if (stats.Armor > 0f)
            yield return GameStatPanel.Stat(panel => panel.VehicleProperties._armorProperty, stats.Armor.ToString("0.#", CultureInfo.InvariantCulture));
        if (stats.Shield > 0f)
            yield return GameStatPanel.Stat(panel => panel.VehicleProperties._shieldProperty, stats.Shield.ToString("0.#", CultureInfo.InvariantCulture));
        yield return GameStatPanel.Stat(panel => panel.VehicleProperties._speedProperty, MercText.Speed(stats.Speed));
        yield return GameStatPanel.Stat(panel => panel.VehicleProperties._weightProperty, stats.Weight.ToString("0.##", CultureInfo.InvariantCulture));
    }

    // The items counted by name, or how many mounts and slots there are for them.
    private static IEnumerable<TableRow> Loadout(VehicleItemData vehicle, UnitLoadout loadout, GameItems items)
    {
        var mounts = RemovedMounts.Remaining(vehicle);
        var stock = vehicle.WeaponMounts?.Count ?? 0;
        if (mounts < stock && loadout.Weapons.Count > 0)
            yield return new TableRow("Weapon mounts", $"{mounts} of {stock}");
        yield return new TableRow("Weapons", Counted(loadout.Weapons.Select(weapon => weapon.Item), items) ?? $"None ({Formats.Count(mounts, "mount")})");
        yield return new TableRow("Modules", Counted(loadout.Modules.Select(module => module.Item), items) ??
                                             $"None ({Formats.Count((vehicle.ModulesMounts ?? []).Sum(mount => mount.ModuleSlots), "slot")})");
    }

    // Each trait's name and effects; a detail column explains the name under the pointer.
    private static void Traits(Transform table, IReadOnlyList<Trait> traits)
    {
        var explained = !HoverCard.IsOn(table);
        StatTable.Part(table, "Traits", traits.Select(trait => new TableRow(trait.Name, Formats.Capitalised(trait.Summary),
            tooltip: explained && trait.Description.Length > 0 ? new KeywordText(trait.Name, "", trait.Description, []) : null)).ToList());
    }

    // "L-PRISM, L-8 ×2", or null for nothing.
    private static string? Counted(IEnumerable<string> guids, GameItems items)
    {
        var counted = guids
            .GroupBy(guid => guid, StringComparer.OrdinalIgnoreCase)
            .Select(group => items.Name(group.Key) + (group.Count() > 1 ? $" ×{group.Count()}" : ""))
            .ToList();
        return counted.Count == 0 ? null : string.Join(", ", counted);
    }

    private static string Plain(float amount) => amount.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Signed(float amount) => amount.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture);

    private static string Percent(float share) => $"{Signed(share * 100f)}%";
}
