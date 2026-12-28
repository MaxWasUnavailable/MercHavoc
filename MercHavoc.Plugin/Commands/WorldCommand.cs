using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Worlds;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc world</c> subcommand: the sector the outfit stands in, and every sector with its distance, holder and
///     maps. <c>way</c> shows the way to a sector; <c>move</c> puts the outfit in one without days passing, for testing.
/// </summary>
internal static class WorldCommand
{
    public const string Usage = "world [way <sector> | move <sector>]";

    public static string Execute(IReadOnlyList<string> args)
    {
        switch (args.Count > 1 ? args[1].ToLowerInvariant() : "")
        {
            case "" when args.Count == 1:
                return List();
            case "way" when args.Count == 3:
                return Describe(OutfitWorld.World.Way(OutfitWorld.Sector, Find(args[2])));
            case "move" when args.Count == 3:
                OutfitWorld.MoveTo(Find(args[2]));
                return List();
            default:
                throw new CommandException($"Usage: merc {Usage}");
        }
    }

    private static Sector Find(string id) => OutfitWorld.World.Sector(id.ToLowerInvariant()) ?? throw new CommandException($"No sector '{id}'");

    private static string List()
    {
        var here = OutfitWorld.Sector;
        return string.Join("\n", OutfitWorld.World.Sectors
            .Select(s => $"  {s.Id} | {s.Name} | {OutfitWorld.World.Days(here, s)} days | {s.Holder.Label}{(s.Home ? ", home" : "")}" +
                         $"{(s.Contest is { } contest ? $", attacked by {contest.By.Label} ({contest.Front}/{SectorContest.Segments})" : "")} | {s.Biome} | " +
                         $"{(s.Places.Count == 0 ? "no maps" : string.Join(", ", s.Places.Select(p => p.Map)))}")
            .Prepend($"Stands in {here.Name} ({here.Id})"));
    }

    private static string Describe(Way way) =>
        $"{string.Join(" > ", way.Sectors.Select(s => s.Name))} | {way.Days} days\n" +
        $"  points {string.Join(" ", way.Points.Select(Describe))}\n" +
        $"  days end at {(way.Days == 0 ? "-" : string.Join(" ", way.Marks.Select(Describe)))}";

    private static string Describe(MapPoint point) => FormattableString.Invariant($"{point.X:0},{point.Y:0}");
}
