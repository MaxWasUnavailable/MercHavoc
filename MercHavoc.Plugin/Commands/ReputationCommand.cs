using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.Contracts;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc reputation</c> actions: list the outfit's notoriety and its standing with every faction, or set one of
///     them, which posts a new board.
/// </summary>
internal static class ReputationCommand
{
    public const string Usage = "reputation [notoriety <n> | standing <faction> <n>]";

    public static string Execute(IReadOnlyList<string> args)
    {
        switch (args.Count > 1 ? args[1].ToLowerInvariant() : "")
        {
            case "" when args.Count == 1:
                break;
            case "notoriety" when args.Count == 3 && int.TryParse(args[2], out var notoriety):
                OutfitContracts.ChangeReputation(reputation => reputation.SetNotoriety(notoriety));
                break;
            case "standing" when args.Count == 4 && int.TryParse(args[3], out var standing):
                var faction = OutfitContracts.Book().Reputation.Rules.Faction(args[2]) ?? throw new CommandException($"No faction '{args[2]}'");
                OutfitContracts.ChangeReputation(reputation => reputation.SetStanding(faction.Id, standing));
                break;
            default:
                throw new CommandException($"Usage: merc {Usage}");
        }

        return List();
    }

    private static string List()
    {
        var reputation = OutfitContracts.Book().Reputation;
        var lines = new List<string> { $"Notoriety {reputation.Notoriety}, ceiling {reputation.Ceiling}; standing recovered up to day {reputation.Recovered.Day}" };
        lines.AddRange(reputation.Rules.Factions.Select(f =>
            $"  {f.Id} | {(f.IsEmployer ? "employer" : "-")} | {(f.Opposition == null ? "-" : "opposition")} | {reputation.StandingWith(f.Id):+0;-0;0} | " +
            $"{reputation.BandWith(f.Id).Name} | hostility {reputation.HostilityOf(f.Id)} | market {(reputation.HasMarketAccess(f.Id) ? "open" : "closed")}"));
        return string.Join("\n", lines);
    }
}
