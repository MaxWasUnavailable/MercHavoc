using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Worlds;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc war</c> subcommand: the week, and who holds and attacks each sector. For testing, without days passing:
///     <c>push</c> moves a front for one of its sides as a contract would, <c>set</c> gives a sector a holder and an attacker
///     whatever the rules say, and <c>weeks</c> lets weeks pass, after which the war waits for the calendar to follow.
/// </summary>
internal static class WarCommand
{
    public const string Usage = "war [push <sector> <holder> <segments> | set <sector> <holder> [<attacker> <front>] | weeks <n>]";

    public static string Execute(IReadOnlyList<string> args)
    {
        var events = new List<WarEvent>();
        switch (args.Count > 1 ? args[1].ToLowerInvariant() : "")
        {
            case "" when args.Count == 1:
                break;
            case "push" when args.Count == 5:
                OutfitWar.Change(war => events.AddRange(war.Shift(Today(war),
                    new FrontMove(FindSector(war, args[2]).Id, FindHolder(war, args[3]).Id, Number(args[4], 1, SectorContest.Segments)))));
                break;
            case "set" when args.Count is 4 or 6:
                OutfitWar.Change(war => war.Set(State(war, args)));
                break;
            case "weeks" when args.Count == 3:
                OutfitWar.Change(war => events.AddRange(war.PassTo(new CalendarDate(Today(war).Day + 7 * Number(args[2], 1, 520)))));
                break;
            default:
                throw new CommandException($"Usage: merc {Usage}");
        }

        return string.Join("\n", events.Select(e => $"  day {e.Day.Day}: {OutfitWar.Describe(e)}").Concat(List(OutfitWar.Current ?? throw new CommandException("The war is unavailable; see the log"))));
    }

    private static IEnumerable<string> List(War war) =>
        war.Sectors.Select(s => $"  {s.Sector.Id} | {OutfitWar.Describe(s)}{(s.RestUntil > war.Week ? $", no attack before week {s.RestUntil}" : "")}")
            .Prepend($"Week {war.Week}, last contract counted {war.LastContract ?? "none"}");

    private static SectorState State(War war, IReadOnlyList<string> args)
    {
        var sector = FindSector(war, args[2]);
        var holder = FindHolder(war, args[3]);
        if (args.Count == 4)
            return !sector.Home || holder == sector.Holder ? new SectorState(sector, holder, null) : throw new CommandException($"{sector.Name} is a home");
        var attacker = FindHolder(war, args[4]);
        if (sector.Home || !attacker.IsHostileTo(holder))
            throw new CommandException(sector.Home ? $"{sector.Name} is a home" : $"{attacker.Label} isn't hostile to {holder.Label}");
        return new SectorState(sector, holder, new SectorContest(attacker, Number(args[5], 1, SectorContest.Segments - 1)));
    }

    // The first day of the war's week, which can be ahead of the calendar's.
    private static CalendarDate Today(War war) => new(1 + 7 * war.Week);

    private static Sector FindSector(War war, string id) => war.World.Sector(id.ToLowerInvariant()) ?? throw new CommandException($"No sector '{id}'");

    private static Holder FindHolder(War war, string id) =>
        war.World.Holder(id.ToLowerInvariant()) ?? throw new CommandException($"No holder '{id}'; there are {string.Join(", ", war.World.Holders.Select(h => h.Id))}");

    private static int Number(string text, int min, int max) =>
        int.TryParse(text, out var number) && number >= min && number <= max ? number : throw new CommandException($"'{text}' must be from {min} to {max}");
}
