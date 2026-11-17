using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Derived;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc modded</c> subcommand: each installed modded chassis with the content derived for it (tier, roles,
///     threat, prices and stock build) and whether variants of the content files override it.
/// </summary>
internal static class ModdedReport
{
    public const string Usage = "modded";

    /// <summary>Lists the derived entries of the installed modded chassis.</summary>
    public static string Run()
    {
        var entries = ModdedUnits.Entries(UnitVariants.Explicit) ??
                      throw new CommandException("The market's prices aren't available yet; this opens from the main game menu");
        var name = GameContent.Names();
        var lines = new List<string> { $"UseModdedUnits is {(ModdedUnits.Enabled ? "on" : "off")}; {entries.Count} installed modded chassis" };
        foreach (var entry in entries)
        {
            var chassis = entry.Chassis;
            lines.Add($"{chassis.Name} | {chassis.Guid} | {chassis.Movement} | pool {chassis.Pool} | " +
                      $"{chassis.Mounts.Weapons.Count} weapon mounts, {chassis.ModuleSlots} module slots | tier {entry.Tier} | " +
                      $"roles {string.Join(", ", entry.Roles)} | threat {entry.Threat} | chassis price {Price(entry.ChassisPrice)}");
            if (entry.IsOverridden)
                lines.Add($"  overridden by variants: {string.Join(", ", entry.OverriddenBy)}");
            else if (entry.Stock is { } stock)
            {
                lines.Add($"  stock variant {stock.Id} | price {Price(entry.StockPrice)}");
                lines.AddRange(stock.Loadout.Weapons.Select(fit => $"    weapon mount {fit.Mount}: {name(fit.Item)}"));
                lines.AddRange(stock.Loadout.Modules.Select(fit => $"    module mount {fit.Mount}, slot {fit.Slot}: {name(fit.Item)}"));
            }
            else
                lines.AddRange(entry.Problems.Select(problem => $"  no stock variant: {problem}"));
        }

        return string.Join("\n", lines);
    }

    private static string Price(int? price) => price?.ToString() ?? "not traded";
}
