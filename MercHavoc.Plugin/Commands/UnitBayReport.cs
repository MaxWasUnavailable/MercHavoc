using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc units</c>, <c>merc stock</c> and <c>merc refit</c> subcommands: the active outfit's units, stock and
///     pending refit. <c>add</c> puts a bare unit or items into the outfit and saves it, as a development aid.
/// </summary>
internal static class UnitBayReport
{
    public const string Usage = "units [select <id> | add <chassis-guid> <name>] | stock [add <item-guid> <count>] | refit";

    /// <summary>Lists the units, the selected one marked with <c>*</c>, after selecting or adding one if asked.</summary>
    public static string Units(IReadOnlyList<string> args)
    {
        var company = Company();
        var action = args.Count > 1 ? args[1].ToLowerInvariant() : "";
        if (action == "select" && args.Count == 3 && int.TryParse(args[2], out var id))
            UnitBay.Select(id);
        else if (action == "add" && args.Count >= 4)
        {
            var selected = company.SelectedUnit;
            company.AddUnit(string.Join(" ", args.Skip(3)), Item(args[2], ContentKind.Vehicle));
            ActiveOutfit.Save();
            UnitBay.FollowSelection(selected);
        }
        else if (action != "")
            throw new CommandException("Usage: merc units [select <id> | add <chassis-guid> <name>]");

        if (company.Units.Count == 0)
            return "No units";

        var name = GameContent.Names();
        return string.Join("\n", company.Units.Select(unit =>
            $"{(unit == company.SelectedUnit ? "*" : " ")} {unit} | {name(unit.Chassis)}{(unit.Variant == null ? "" : $" ({unit.Variant})")} | condition {unit.Condition:0.##} | " +
            $"{MercText.State(company.StateOf(unit))} | " +
            $"{Describe(unit.Loadout)}" +
            (unit.Changes.IsNone ? "" : $" | {Describe(unit.Changes)}") +
            (unit.Sections.Count == 0 ? "" : $" | sections {UnitSections.Describe(unit, name)}")));
    }

    // "locked [0:EXOR Railgun, 2.0:Loader I] | mounts [weapon 1: Light/Medium Ballistic/Experimental, module 3: Armor x3] | traits [field-conversion]".
    private static string Describe(ChassisChanges changes)
    {
        var name = GameContent.Names();
        var locked = changes.Locked.Weapons.Select(w => $"{w.Mount}:{name(w.Item)}")
            .Concat(changes.Locked.Modules.Select(m => $"{m.Mount}.{m.Slot}:{name(m.Item)}"))
            .Concat(changes.Locked.Supports.Select(s => $"support {s.Slot}:{name(s.Item)}"));
        var mounts = changes.WeaponMounts.Select(m => $"weapon {m.Mount}: {string.Join("/", m.Spec.Sizes)} {string.Join("/", m.Spec.Types)}" +
                                                       string.Concat(m.Spec.Modifiers.Select(x => $" {x.Type} {x.Amount:0.##}")))
            .Concat(changes.ModuleMounts.Select(m => $"module {m.Mount}: {m.Spec.MountType} x{m.Spec.Slots}"));
        return $"locked [{string.Join(", ", locked)}] | mounts [{string.Join(", ", mounts)}] | {Describe(changes.Traits)}";
    }

    /// <summary>Lists the items in stock, after adding some if asked.</summary>
    public static string Stock(IReadOnlyList<string> args)
    {
        var company = Company();
        if (args.Count > 1)
        {
            if (args[1].ToLowerInvariant() != "add" || args.Count != 4 || !int.TryParse(args[3], out var count) || count < 1)
                throw new CommandException("Usage: merc stock [add <item-guid> <count>]");
            company.AddStock(Item(args[2], ContentKind.Equipment, ContentKind.Module), count);
            ActiveOutfit.Save();
        }

        var name = GameContent.Names();
        var items = company.Stock.Items;
        return items.Count == 0 ? "Nothing in stock" : string.Join("\n", items.Select(item => $"{item.Count}x {name(item.Item)} ({item.Item})"));
    }

    /// <summary>Shows what the selected unit's refit would fit and remove if the vehicle builder closed now, and what it would take.</summary>
    public static string Refit()
    {
        var unit = Company().SelectedUnit ?? throw new CommandException("The outfit has no units");
        var change = UnitBay.Pending() ?? throw new CommandException($"The active loadout isn't on unit {unit}'s chassis");
        if (change.IsEmpty)
            return $"No refit pending for unit {unit}";

        var rates = EconomyRates.Refit;
        var takes = rates == null ? "" : $"; it would cost {rates.CostPerItem * change.ItemCount} Scrip and put the unit in work for {rates.Days} day(s)";
        return $"Pending refit of unit {unit}: {UnitBay.Describe(change)}{takes}";
    }

    // The game's identifier of the loaded item with identifier guid, which must be of one of the kinds.
    private static string Item(string guid, params ContentKind[] kinds) =>
        GameContent.Catalog().TryGet(guid, out var item) && kinds.Contains(item.Kind)
            ? item.Guid
            : throw new CommandException($"'{guid}' is not a loaded {string.Join(" or ", kinds).ToLowerInvariant()} item");

    private static Company Company() => ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");

    /// <summary>"traits [reinforced-plating: armor +15%, top speed -5%; quick-loaders: reload speed +10%]".</summary>
    public static string Describe(IReadOnlyList<Trait> traits) => $"traits [{string.Join("; ", traits.Select(t => $"{t.Id}: {t.Summary}"))}]";

    /// <summary>The loadout as one line of item names by mount and slot.</summary>
    public static string Describe(UnitLoadout loadout)
    {
        var name = GameContent.Names();
        return $"weapons [{string.Join(", ", loadout.Weapons.Select(w => $"{w.Mount}:{name(w.Item)}"))}] | " +
               $"modules [{string.Join(", ", loadout.Modules.Select(m => $"{m.Mount}.{m.Slot}:{name(m.Item)}"))}] | " +
               $"supports [{string.Join(", ", loadout.Supports.Select(s => $"{s.Slot}:{name(s.Item)}"))}]";
    }
}
