using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc units</c>, <c>merc stock</c>, <c>merc pieces</c> and <c>merc refit</c> subcommands: the active outfit's
///     units, stock, chassis pieces and pending refit. <c>add</c> puts a bare unit, a variant as
///     built or items into the outfit and saves it, as a development aid; <c>units rename</c> gives a unit a nickname, or its default name back without one, as the
///     Unit Bay's header does; <c>pieces assemble</c> assembles a unit as the Unit Bay's "Assemble" does.
/// </summary>
internal static class UnitBayReport
{
    public const string Usage = "units [add <chassis-guid> <name> | add variant <id> | rename <id> [<nickname>]] | stock [add <item-guid> <count>] | pieces [assemble <chassis-guid>/[<variant>]] | refit";

    /// <summary>Lists the units, the one in the active loadout marked with <c>*</c>, after adding one if asked.</summary>
    public static string Units(IReadOnlyList<string> args)
    {
        var company = Company();
        var action = args.Count > 1 ? args[1].ToLowerInvariant() : "";
        if (action == "add" && args.Count >= 4)
        {
            if (args[2].ToLowerInvariant() == "variant")
            {
                var variant = UnitVariants.Current.Find(args[3]) ?? throw new CommandException($"There is no variant '{args[3]}'");
                company.AddUnit(variant.Name, variant.Chassis, variant.Loadout, variant.Id, variant.Changes);
            }
            else
                company.AddUnit(string.Join(" ", args.Skip(3)), Item(args[2], ContentKind.Vehicle));

            ActiveOutfit.Save();
            UnitBay.FollowRoster();
        }
        else if (action == "rename" && args.Count >= 3 && int.TryParse(args[2], out var id))
            ActiveOutfit.Rename(id, string.Join(" ", args.Skip(3)));
        else if (action != "")
            throw new CommandException("Usage: merc units [add <chassis-guid> <name> | add variant <id> | rename <id> [<nickname>]]");

        if (company.Units.Count == 0)
            return "No units";

        var name = GameContent.Names();
        return string.Join("\n", company.Units.Select(unit =>
            $"{(unit == UnitBay.ActiveUnit ? "*" : " ")} {unit} | {name(unit.Chassis)}{(unit.Variant == null ? "" : $" ({unit.Variant})")} | condition {unit.Condition:0.##} | " +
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
            .Concat(changes.Locked.Modules.Select(m => $"{m.Mount}.{m.Slot}:{name(m.Item)}"));
        var mounts = changes.WeaponMounts.Select(m => m.Spec.IsRemoved
                ? $"weapon {m.Mount}: removed"
                : $"weapon {m.Mount}: {string.Join("/", m.Spec.Sizes)} {string.Join("/", m.Spec.Types)}" +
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

    /// <summary>
    ///     Lists the chassis pieces by key (<see cref="UnitAssembly.Key" />), name and count against a full set, after
    ///     assembling a unit from the pieces of a key if asked.
    /// </summary>
    public static string Pieces(IReadOnlyList<string> args)
    {
        var company = Company();
        var assembled = "";
        if (args.Count > 1)
        {
            if (args[1].ToLowerInvariant() != "assemble" || args.Count != 3)
                throw new CommandException("Usage: merc pieces [assemble <chassis-guid>/[<variant>]]");
            assembled = $"Assembled unit {UnitAssembly.Assemble(UnitAssembly.Parse(args[2]))}\n";
        }

        var builds = OutfitDebrief.Builds();
        var pieces = company.ChassisPieces.Items;
        return assembled + (pieces.Count == 0
            ? "No chassis pieces"
            : string.Join("\n", pieces.Select(p => $"{UnitAssembly.Key(p.Piece)} | {builds.NameOf(p.Piece)} | {p.Count}/{UnitAssembly.Needed(p.Piece)?.ToString() ?? "?"}")));
    }

    /// <summary>Shows what the active unit's pending refit fits and removes on each mount, and what confirming it would take.</summary>
    public static string Refit()
    {
        Company();
        var unit = UnitBay.ActiveUnit ?? throw new CommandException("No unit is in the active loadout");
        var plan = UnitBay.PendingPlan() ?? throw new CommandException($"The active loadout isn't on unit {unit}'s chassis, or the refit rates aren't loaded");
        if (plan.IsEmpty)
            return $"No refit pending for unit {unit}";

        var name = GameContent.Names();
        string Items(IEnumerable<GearStock> items) => string.Join(", ", items.Select(item => $"{item.Count}x {name(item.Item)}"));
        var mounts = plan.Mounts.Select(m => $"{m.Kind.ToString().ToLowerInvariant()} {m.Number}: -[{Items(m.Removed)}] +[{Items(m.Fitted)}]");
        return $"Pending refit of unit {unit}: {UnitBay.Describe(plan.Change)}; {string.Join("; ", mounts)}" +
               $"{(plan.WeaponGroupsChanged ? "; weapon groups changed" : "")}; it would cost {plan.Cost} Scrip and put the unit in work for {plan.Days} day(s)";
    }

    // The game's identifier of the loaded item with identifier guid, which must be of one of the kinds and not a support item.
    private static string Item(string guid, params ContentKind[] kinds) =>
        GameContent.Catalog().TryGet(guid, out var item) && kinds.Contains(item.Kind) && !GameContent.IsSupportGuid()(item.Guid)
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
               $"modules [{string.Join(", ", loadout.Modules.Select(m => $"{m.Mount}.{m.Slot}:{name(m.Item)}"))}]";
    }
}
