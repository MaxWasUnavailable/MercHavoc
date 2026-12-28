using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using MercHavoc.Plugin.Items;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using VehicleRows = ItemInformationPanel_VehicleProperties;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>What the game shows of an item, in the parts of a <see cref="StatTable" />.</summary>
/// <param name="identity">Its type and a weapon's size.</param>
/// <param name="parts">Its numbers, each part with its heading: "Properties", then the item's own, such as "Damage".</param>
/// <param name="shown">The effect kinds of its item variant that have a stat's row, which shows their change.</param>
internal sealed class ItemSheet(IReadOnlyList<TableRow> identity, IReadOnlyList<(string Title, List<TableRow> Rows)> parts, IReadOnlyCollection<TraitEffectKind> shown)
{
    public IReadOnlyList<TableRow> Identity { get; } = identity;
    public IReadOnlyList<(string Title, List<TableRow> Rows)> Parts { get; } = parts;
    public IReadOnlyCollection<TraitEffectKind> Shown { get; } = shown;
}

/// <summary>
///     The Engineering card's stat rows (<see cref="ItemInformationPanel" />), as a copy that is never shown: the game fills it
///     for an item, and its rows' names, values and property types are read from it. An item variant's changes are put on the
///     rows they change (<see cref="StatChange" />).
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._itemPropertyTypeData))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._nameText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._valueText))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._typeProperty))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._sizeProperty))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._rofProperty))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._magSizeProperty))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._reloadTimeProperty))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._reloadRateProperty))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._spreadProperty))]
[RequiresMember(typeof(ItemInformationPanel_ModuleProperties), nameof(ItemInformationPanel_ModuleProperties._weightProperty))]
[RequiresMember(typeof(ItemInformationPanel_ModuleProperties), nameof(ItemInformationPanel_ModuleProperties._weightModifierProperty))]
[RequiresMember(typeof(ItemInformationPanel_ModuleProperties), nameof(ItemInformationPanel_ModuleProperties._reloadProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._healthProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._armorProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._shieldProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._speedProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._weightProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._specialIntegratedAPSProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._specialIntegratedTurretProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._specialDozerBladesProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._specialAblativeArmorProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._specialRearmSpeedProperty))]
[RequiresMember(typeof(VehicleRows), nameof(VehicleRows._radarRangeProperty))]
internal static class GameStatPanel
{
    /// <summary>Makes the copy, which the first item or unit shown would otherwise make.</summary>
    public static void Prepare() => Panel();

    /// <summary>The row of <paramref name="item" />'s type, such as "Type Walker"; none for an item without one.</summary>
    public static IEnumerable<TableRow> TypeOf(ItemData item)
    {
        var type = item.ItemType == null ? null : item.ItemType.ItemPropertyTypeData;
        return type == null ? [] : [Row(type, "", "")];
    }

    /// <summary>A row with <paramref name="value" /> and the name, icon and colour of the stat <paramref name="stat" /> picks.</summary>
    public static TableRow Stat(Func<ItemInformationPanel, ItemPropertyCardHandler> stat, string value) => Read(stat(Panel()), value);

    /// <summary>What the game shows of <paramref name="item" />, a weapon or module, with its item variant's changes on their rows.</summary>
    public static ItemSheet Of(ItemData item)
    {
        var panel = Panel();
        Fill(panel, item);
        var effects = ItemVariants.Of(item)?.AllEffects ?? [];
        var shown = new HashSet<TraitEffectKind>();
        List<TableRow> identity = [], properties = [];
        var title = "";
        foreach (var row in panel.GetComponentsInChildren<ItemPropertyCardHandler>(true).Where(row => row.gameObject.activeSelf))
        {
            if (IsHeading(row))
            {
                title = Read(row, "").Name;
                continue;
            }

            if (row == panel._typeProperty || row == panel.WeaponProperties._sizeProperty)
            {
                identity.Add(Row(row._itemPropertyTypeData, "", ""));
                continue;
            }

            var kind = KindOf(panel, row, item);
            if (kind is { } changed)
                shown.Add(changed);
            properties.Add(Read(row, row._valueText.text, kind is { } k ? Change(panel, row, effects, k) : null));
        }

        return new ItemSheet(identity, Parts(item, title, properties, effects, shown), shown);
    }

    /// <summary>
    ///     The rows of <paramref name="panel" />, filled for <paramref name="item" />, whose stats effects can change, each
    ///     with the effect kind and what <paramref name="effects" /> change on it, null for nothing.
    /// </summary>
    public static IEnumerable<(ItemPropertyCardHandler Row, TraitEffectKind Kind, StatChange? Change)> StatRows(ItemInformationPanel panel, ItemData item,
        IReadOnlyList<TraitEffect> effects) =>
        from row in panel.GetComponentsInChildren<ItemPropertyCardHandler>(true)
        where row.gameObject.activeSelf && !IsHeading(row) && row != panel._typeProperty && row != panel.WeaponProperties._sizeProperty &&
              (panel._propertiesList == null || !row.transform.IsChildOf(panel._propertiesList.transform))
        let kind = KindOf(panel, row, item)
        where kind != null
        select (row, kind.Value, Change(panel, row, effects, kind.Value));

    // The game formats the numbers in the current culture; the table's are in the invariant one.
    private static void Fill(ItemInformationPanel panel, ItemData item)
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            panel.SetItemData(item);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // The stat rows, then those of the item's own property list, whose sub-headers start new parts; an item variant's rows
    // in that list are left out. Damage that effects changed has its change, and its kind is added to shown.
    private static List<(string Title, List<TableRow> Rows)> Parts(ItemData item, string title, List<TableRow> properties, IReadOnlyList<TraitEffect> effects,
        HashSet<TraitEffectKind> shown)
    {
        var parts = new List<(string Title, List<TableRow> Rows)> { (title, properties) };
        var rows = properties;
        foreach (var property in item.Properties ?? [])
        {
            var type = property?.PropertyTypeData;
            if (type == null || CardKeywordLines.IsOwn(type) || type.PropertyType == ItemPropertyTypeData.Type.Spacer)
                continue;
            var isScaled = DamageRows.IsScaled(property!);
            if (isScaled)
                shown.Add(TraitEffectKind.Damage);
            var row = Row(type, property!.Name, property.Value, isScaled ? StatChange.Of(effects, TraitEffectKind.Damage) : null);
            if (type.PropertyType != ItemPropertyTypeData.Type.Subheader)
            {
                rows.Add(row);
                continue;
            }

            rows = parts.FirstOrDefault(part => part.Title == row.Name).Rows;
            if (rows == null)
                parts.Add((row.Name, rows = []));
        }

        return parts;
    }

    // The effect kind that changes the stat of a row, or null for none.
    private static TraitEffectKind? KindOf(ItemInformationPanel panel, ItemPropertyCardHandler row, ItemData item)
    {
        var weapon = panel.WeaponProperties;
        if (row == weapon._rofProperty)
            return TraitEffectKind.FireRate;
        if (row == weapon._magSizeProperty)
            return TraitEffectKind.Magazine;
        if (row == weapon._reloadTimeProperty || row == weapon._reloadRateProperty)
            return TraitEffectKind.ReloadTime;
        if (row == weapon._spreadProperty)
            return TraitEffectKind.Spread;
        if (item is not ModuleItemData)
            return null;
        return row == panel.ModuleProperties._weightProperty ? TraitEffectKind.Weight : TraitEffectKind.Strength;
    }

    private static StatChange? Change(ItemInformationPanel panel, ItemPropertyCardHandler row, IReadOnlyList<TraitEffect> effects, TraitEffectKind kind)
    {
        if (row == panel.WeaponProperties._reloadRateProperty)
            return StatChange.OfReloadRate(effects);
        var change = StatChange.Of(effects, kind);
        // A module's penalties count the other way: a negative value, or weight added in percent.
        var isPenalty = row._valueText.text.StartsWith("-", StringComparison.Ordinal) != (row == panel.ModuleProperties._weightModifierProperty);
        return isPenalty ? change?.Reversed : change;
    }

    private static bool IsHeading(ItemPropertyCardHandler row) =>
        row._itemPropertyTypeData != null && row._itemPropertyTypeData.PropertyType == ItemPropertyTypeData.Type.Subheader;

    // A row of the copy with a value; its text stands in for a type without a name.
    private static TableRow Read(ItemPropertyCardHandler row, string value, StatChange? change = null)
    {
        var type = row._itemPropertyTypeData;
        return new TableRow(type == null ? row._nameText.text : NameOf(type, row._nameText.text), value, type, change);
    }

    // A row of type, whose own name and default value stand in as ItemPropertyCardHandler.SetItemProperty has them.
    private static TableRow Row(ItemPropertyTypeData type, string name, string value, StatChange? change = null) =>
        new(NameOf(type, name), string.IsNullOrEmpty(value) ? GameItems.Localized(type.LocalizedDefaultValueString, type.DefaultValue) : value, type, change);

    // The name the game shows for type: some types share an unlocalized name, as armor and health do.
    private static string NameOf(ItemPropertyTypeData type, string fallback) =>
        GameItems.Localized(type.LocalizedTypeNameString, string.IsNullOrEmpty(type.TypeName) ? fallback : type.TypeName);

    private static ItemInformationPanel Panel()
    {
        var templates = NativeTemplates.Current ?? throw new InvalidOperationException("The game's stat rows are only available once the native menu tabs were installed.");
        return NativeClone.Prepare(templates.ItemInformation, "item stats", copy =>
        {
            NativeClone.Strip(copy, typeof(ItemInformationPanel), typeof(ItemPropertyCardHandler));
            return copy.GetComponent<ItemInformationPanel>();
        }).State;
    }
}
