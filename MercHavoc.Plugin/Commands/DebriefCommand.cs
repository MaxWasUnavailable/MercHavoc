using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc debrief</c> and <c>merc repair</c> subcommands: the last contract's debrief, closing it with salvage
///     picks as the after-action report does, and repairing a unit.
/// </summary>
internal static class DebriefCommand
{
    public const string Usage = "debrief [close [<pick>...]] | repair <unit-id>";

    /// <summary>Shows the debrief, after closing it with the picks (indexes in the salvage pool) if asked.</summary>
    public static string Debrief(IReadOnlyList<string> args)
    {
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");
        if (args.Count > 1)
        {
            if (args[1].ToLowerInvariant() != "close")
                throw new CommandException("Usage: merc debrief [close [<pick>...]]");
            var picks = args.Skip(2).Select(arg => int.TryParse(arg, out var i) ? i : throw new CommandException($"'{arg}' isn't a pick index")).ToList();
            OutfitDebrief.Close(picks);
        }

        return company.Debrief is { } debrief ? $"'{debrief.ContractName}' (day {debrief.Date.Day}): {OutfitDebrief.Describe(debrief)}" : "No debrief";
    }

    /// <summary>Repairs a unit and describes the repair.</summary>
    public static string Repair(IReadOnlyList<string> args)
    {
        if (args.Count != 2 || !int.TryParse(args[1], out var unitId))
            throw new CommandException("Usage: merc repair <unit-id>");

        var outcome = UnitRepairs.Repair(unitId);
        return $"Repaired unit {outcome.Unit}: {UnitRepairs.Describe(outcome.Quote)}" +
               (outcome.Job == null ? "" : $"; in work until day {outcome.Job.Completes.Day}");
    }
}
