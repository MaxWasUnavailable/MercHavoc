using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc contract</c> actions: list the board, accept a contract (loading its mission), report standing and
///     settled contracts, and testing aids for a running contract's mission and for authoring templates.
/// </summary>
internal static class ContractCommand
{
    public const string Usage =
        "contract [list | accept <n> | report | complete [all] | time <seconds> | missions | scene]";

    private const int RecentContracts = 5;

    public static string Execute(IReadOnlyList<string> args)
    {
        if (!MercMode.State.IsActive)
            throw new CommandException("Contracts exist only in merc mode");

        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "list")
        {
            case "list":
                return List();
            case "accept":
                if (args.Count < 2 || !int.TryParse(args[1], out var index))
                    throw new CommandException("Usage: merc contract accept <n>");
                var accepted = OutfitContracts.Accept(index);
                return $"Accepted contract '{accepted.Name}'; loading {accepted.Map}";
            case "report":
                return Report();
            case "complete":
                var completed = ContractRun.CompleteObjectives(args.Count > 1 && args[1].ToLowerInvariant() == "all");
                return $"Completed the targets of {completed} objective(s)";
            case "time":
                if (args.Count < 2 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                    throw new CommandException("Usage: merc contract time <seconds>");
                ContractRun.SetRemainingSeconds(seconds);
                return $"The contract's time limit runs out in {seconds:0.#}s";
            case "missions":
                return MissionSurvey.Missions();
            case "scene":
                return MissionSurvey.Scene();
            default:
                throw new CommandException($"Usage: merc {Usage}");
        }
    }

    private static string List()
    {
        var board = OutfitContracts.Board();
        var book = OutfitContracts.Book();
        var lines = new List<string>();
        if (book.Accepted is { } accepted)
            lines.Add($"Accepted: {accepted.Name} for {accepted.EmployerName}{(ContractRun.Active ? " (mission running)" : "")}");
        lines.AddRange(board.Select((c, i) => $"{i}: {Describe(c)} | standing {book.StandingWith(c.EmployerId):+0;-0;0}"));
        return lines.Count == 0 ? "No contracts on the board" : string.Join("\n", lines);
    }

    private static string Describe(Contract c)
    {
        var objectives = string.Join(", ", MissionTemplates.ObjectiveLines(c).Select(o => o.Required ? o.Text : $"{o.Text} (bonus)"));
        var limit = c.TimeLimitSeconds is { } seconds ? $"{seconds / 60} min" : "none";
        var enemies = c.Enemies.EnemyType == null ? "map's own" : c.Enemies.EnemyType;
        var failures = string.Join(", ", c.FailureConditions());
        return $"{c.Name} | {c.EmployerName} vs {c.TargetName} | {c.Region}: {c.Map} ({c.Mission}) | difficulty {c.Difficulty} | " +
               $"objectives: {objectives} | time limit {limit} | fails on: {failures} | {c.Days} days | " +
               $"pay {c.Pay} Scrip + {c.BonusPerObjective} per bonus | salvage {c.SalvageSharePercent}% | " +
               $"enemies {enemies}, spawn x{c.Enemies.SpawnModifier:0.##}, points x{c.Enemies.PointLimitModifier:0.##} | " +
               $"briefing: {c.Briefing ?? "none"}";
    }

    private static string Report()
    {
        var book = OutfitContracts.Book();
        var company = ActiveOutfit.Company!;
        var lines = new List<string>
        {
            $"{ActiveOutfit.Name} | {company.Date} | {company.Funds} Scrip",
            $"Accepted: {(book.Accepted == null ? "none" : Describe(book.Accepted))}",
            "Standing: " + (book.Standing.Count == 0 ? "none" : string.Join(", ", book.Standing.Select(s => $"{s.Key} {s.Value:+0;-0;0}"))),
            $"Settled ({book.History.Count}, newest first):"
        };
        lines.AddRange(book.History.Reverse().Take(RecentContracts).Select(r =>
            $"  day {r.Date.Day} | {r.Name} for {r.EmployerId} | {r.Ending} | {r.Pay} Scrip | standing {r.StandingChange:+0;-0;0}"));
        return string.Join("\n", lines);
    }
}
