using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Deployment;
using MercHavoc.Plugin.Worlds;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc contract</c> actions: list the board, accept a contract at its place without the days there (opening its
///     squad selection, see <see cref="DeployCommand" />), or set out for it (<c>travel</c>) and let a day of the trip pass
///     (<c>day</c>), choose the squad on arrival (<c>squad</c>), give it up, report reputation and settled contracts, and testing aids for a running contract's
///     mission and for authoring templates.
/// </summary>
internal static class ContractCommand
{
    public const string Usage =
        "contract [list | accept <n> | travel <n> | day | squad | giveup | report | complete [all] | fail <objective> | time <seconds> | missions | scene | types | places | template <n> <id> [<twist>] [seed=<number>] | turn <n> | " +
        $"objective <n> {ObjectiveUsage}]";

    private const string ObjectiveUsage =
        "survive <seconds> [bonus] [label...] | reach <place> [radius] [bonus] [label...] | recover <place> [<deliverTo>] [radius] [bonus] | " +
        $"protect {ProtectUsage} | only";

    private const string ProtectUsage = "<sites|structures:<objective>> [place=<place>] [lose=any|all|<n>] [until=<seconds>|cleared] [health=<n>] [turrets=<n>] [artillery=<n>] [bonus] [label...]";

    private const string Places = "sectors|sector:<name>|waveArea|nearObjective:<id>|nearExtraction";

    private const int RecentContracts = 5;

    public static string Execute(IReadOnlyList<string> args)
    {
        if (!OutfitSession.IsActive)
            throw new CommandException("Contracts need a loaded outfit");

        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "list")
        {
            case "list":
                return List();
            case "accept":
                if (args.Count < 2 || !int.TryParse(args[1], out var index))
                    throw new CommandException("Usage: merc contract accept <n>");
                var there = Offer(index);
                if (OutfitWorld.World.SectorOf(there.Map, there.Layout) is { } sector)
                    OutfitWorld.MoveTo(sector);
                OutfitContracts.Accept(there.Id);
                return ChooseSquad();
            case "travel":
                if (args.Count < 2 || !int.TryParse(args[1], out var far))
                    throw new CommandException("Usage: merc contract travel <n>");
                OutfitContracts.Accept(Offer(far).Id);
                return Trip();
            case "day":
                var stop = OutfitContracts.TravelDay(false);
                return $"{Trip()}, {(stop == TravelStop.None ? "goes on" : $"stops: {stop}")}";
            case "squad":
                return ChooseSquad();
            case "giveup":
                var record = OutfitContracts.GiveUp();
                return $"Gave up '{record.Name}': standing {record.StandingChange:+0;-0;0}, notoriety {record.NotorietyChange:+0;-0;0}; stands in {OutfitWorld.Sector.Name}";
            case "report":
                return Report();
            case "complete":
                var completed = ContractRun.CompleteObjectives(args.Count > 1 && args[1].ToLowerInvariant() == "all");
                return $"Completed the targets of {completed} objective(s)";
            case "fail":
                if (args.Count < 2)
                    throw new CommandException("Usage: merc contract fail <objective>");
                var failed = ContractRun.FailObjective(args[1]);
                return failed == 0 ? $"Objective '{args[1]}' has no target left to fail" : $"Failed {failed} target(s) of objective '{args[1]}'";
            case "objective":
                return Objective(args);
            case "template":
                const string seedKey = "seed=";
                var more = args.Skip(3).ToList();
                var given = more.FirstOrDefault(arg => arg.StartsWith(seedKey, StringComparison.OrdinalIgnoreCase));
                var seed = 0L;
                if (args.Count < 3 || !int.TryParse(args[1], out var slot) || (given != null && !long.TryParse(given.Substring(seedKey.Length), out seed)))
                    throw new CommandException("Usage: merc contract template <n> <template id> [<twist id>] [seed=<number>]");
                return $"{slot}: {Describe(OutfitContracts.Repost(slot, args[2], more.FirstOrDefault(arg => arg != given), given == null ? null : seed))}";
            case "turn":
                if (args.Count < 2 || !int.TryParse(args[1], out var turned))
                    throw new CommandException("Usage: merc contract turn <n>");
                return $"{turned}: {Describe(OutfitContracts.Turn(turned))}";
            case "time":
                if (args.Count < 2 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                    throw new CommandException("Usage: merc contract time <seconds>");
                ContractRun.SetRemainingSeconds(seconds);
                return $"The contract's time limit runs out in {seconds:0.#}s";
            case "missions":
                return MissionSurvey.Missions();
            case "scene":
                return MissionSurvey.Scene();
            case "types":
                return MissionSurvey.ObjectiveTypes();
            case "places":
                return MissionSurvey.Places();
            default:
                throw new CommandException($"Usage: merc {Usage}");
        }
    }

    // objective <n> survive|reach ... gives a board contract an objective the game mode adds; objective <n> only drops the
    // mission's own objectives.
    private static string Objective(IReadOnlyList<string> args)
    {
        if (args.Count < 3 || !int.TryParse(args[1], out var index))
            throw new CommandException($"Usage: merc contract objective <n> {ObjectiveUsage}");
        var kind = args[2].ToLowerInvariant();
        var changed = kind switch
        {
            "only" => OutfitContracts.ChangeObjectives(index, c => c.Objectives.Where(o => o.Spec != null).ToList()),
            "survive" or "reach" or "recover" => OutfitContracts.ChangeObjectives(index, c => c.Objectives.Append(Added(c, kind, args.Skip(3).ToList())).ToList()),
            "protect" => OutfitContracts.ChangeObjectives(index, c => c.Objectives.Append(Protecting(c, args.Skip(3).ToList())).ToList()),
            _ => throw new CommandException($"Usage: merc contract objective <n> {ObjectiveUsage}")
        };
        return $"Contract '{changed.Name}' objectives: " + string.Join(", ", changed.Objectives.Select(o =>
            $"{o.Id} '{o.Label}' ({(o.Required ? "required" : "bonus")}{(o.Spec == null ? "" : $", {o.Spec}")})"));
    }

    private static ContractObjective Added(Contract contract, string kind, List<string> rest)
    {
        ObjectiveSpec spec;
        if (kind == "survive")
        {
            if (rest.Count == 0 || !int.TryParse(rest[0], out var seconds) || seconds < 1)
                throw new CommandException("Usage: merc contract objective <n> survive <seconds> [bonus] [label...]");
            spec = ObjectiveSpec.Survive(seconds);
            rest.RemoveAt(0);
        }
        else
        {
            var place = TakePlace(rest) ?? throw new CommandException(kind == "reach"
                ? $"Usage: merc contract objective <n> reach <{Places}> [radius] [bonus] [label...]"
                : $"Usage: merc contract objective <n> recover <{Places}> [<deliverTo>] [radius] [bonus]");
            var deliverTo = kind == "recover" ? TakePlace(rest) ?? ObjectiveSpec.DefaultDelivery : null;
            var radius = ObjectiveSpec.DefaultRadius;
            if (rest.Count > 0 && double.TryParse(rest[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var given))
            {
                radius = given;
                rest.RemoveAt(0);
            }

            spec = deliverTo == null ? ObjectiveSpec.Reach(place, radius) : ObjectiveSpec.Recover(place, "Deliver cargo", deliverTo, radius);
        }

        var bonus = rest.Count > 0 && rest[0].ToLowerInvariant() == "bonus";
        if (bonus)
            rest.RemoveAt(0);
        var label = rest.Count > 0 ? string.Join(" ", rest) : kind switch
        {
            "survive" => "Hold out",
            "reach" => "Reach the marker",
            _ => "Recover cargo"
        };
        return new ContractObjective($"{kind}-{contract.Objectives.Count(o => o.Spec != null) + 1}", label, !bonus, spec);
    }

    // Takes the first of rest when it is a place an objective can have.
    private static ForcePlacement? TakePlace(List<string> rest)
    {
        var place = rest.Count == 0 ? null : ForcePlacement.Parse(rest[0]);
        if (place is not { TakesObjectives: true })
            return null;
        rest.RemoveAt(0);
        return place;
    }

    // protect <sites|structures:<objective>> [place=..] [lose=..] [until=..] [health=..] [turrets=..] [bonus] [label...]
    private static ContractObjective Protecting(Contract contract, List<string> rest)
    {
        var usage = new CommandException($"Usage: merc contract objective <n> protect {ProtectUsage}");
        if (rest.Count == 0)
            throw usage;
        var what = rest[0];
        rest.RemoveAt(0);
        var terms = what.StartsWith("structures:")
            ? new ProtectTerms(0, what.Substring("structures:".Length))
            : int.TryParse(what, out var sites) && sites is >= 1 and <= ProtectTerms.MaxSites ? new ProtectTerms(sites) : throw usage;
        ForcePlacement? place = null;
        while (rest.Count > 0 && rest[0].Split(['='], 2) is [var key, var value])
        {
            rest.RemoveAt(0);
            switch (key)
            {
                case "place":
                    place = ForcePlacement.Parse(value) is { TakesObjectives: true } parsed ? parsed : throw usage;
                    break;
                case "lose":
                    terms = terms with { Losses = value == "all" ? null : value == "any" ? 1 : int.TryParse(value, out var n) && n >= 1 ? n : throw usage };
                    break;
                case "until":
                    terms = value == "cleared" ? terms with { UntilCleared = true }
                        : int.TryParse(value, out var seconds) && seconds >= 1 ? terms with { Seconds = seconds } : throw usage;
                    break;
                case "health":
                    terms = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var health) && health > 0
                        ? terms with { Health = health }
                        : throw usage;
                    break;
                case "turrets":
                    terms = int.TryParse(value, out var turrets) && turrets is >= 0 and <= SiteTurrets.MaxTurrets
                        ? terms with { Turrets = new IntRange(turrets, turrets) }
                        : throw usage;
                    break;
                case "artillery":
                    terms = int.TryParse(value, out var artillery) && artillery is >= 0 and <= SiteArtillery.MaxArtillery
                        ? terms with { Artillery = new IntRange(artillery, artillery) }
                        : throw usage;
                    break;
                default:
                    throw usage;
            }
        }

        var bonus = rest.Count > 0 && rest[0].ToLowerInvariant() == "bonus";
        if (bonus)
            rest.RemoveAt(0);
        else if (!terms.HasUntil)
            throw new CommandException("A required protect objective needs until=<seconds>|cleared");
        var label = rest.Count > 0 ? string.Join(" ", rest) : "Protect the site";
        return new ContractObjective($"protect-{contract.Objectives.Count(o => o.Spec != null) + 1}", label, !bonus, ObjectiveSpec.Protecting(terms, place));
    }

    private static Contract Offer(int index)
    {
        var board = OutfitContracts.Board();
        return index >= 0 && index < board.Count ? board[index] : throw new CommandException($"Pick a contract from 0 to {board.Count - 1}.");
    }

    private static string ChooseSquad()
    {
        var selection = SquadSelection.Begin(true);
        return $"Choosing the squad for contract '{selection.Contract.Name}'" +
               (SquadSelectionScreen.Current == null ? " without a screen; use 'merc deploy'" : "") + $"\n{DeployCommand.Report(selection)}";
    }

    private static string Trip()
    {
        var today = ActiveOutfit.Company!.Date;
        return OutfitWorld.Journey is { } journey
            ? $"{today}, in {OutfitWorld.Sector.Name}, {journey.DaysLeft(today)} day(s) to {journey.Site.Map}"
            : $"{today}, in {OutfitWorld.Sector.Name}";
    }

    private static string List()
    {
        var board = OutfitContracts.Board();
        var book = OutfitContracts.Book();
        var lines = new List<string>();
        if (book.Accepted is { } accepted)
            lines.Add($"Accepted: {accepted.Name} for {accepted.EmployerName}{(ContractRun.Active ? " (mission running)" : "")}");
        lines.AddRange(board.Select((c, i) => $"{i}: {Describe(c)} | standing {book.Reputation.StandingWith(c.EmployerId):+0;-0;0}"));
        return lines.Count == 0 ? "No contracts on the board" : string.Join("\n", lines);
    }

    private static string Describe(Contract c)
    {
        var objectives = string.Join(", ", MissionTemplates.ObjectiveLines(c).Select(o => (c.IsStaged ? $"{o.Stage}: " : "") + (o.Required ? o.Text : $"{o.Text} (bonus)"))
            .Concat(c.Objectives.Where(o => o.Hidden).Select(o => $"{o.Stage}: {o.Label} (hidden)")));
        var limit = c.TimeLimitSeconds is { } seconds ? $"{seconds / 60} min" : "none";
        var enemies = c.Enemies.EnemyType == null ? "map's own" : c.Enemies.EnemyType;
        var failures = string.Join(", ", c.FailureConditions());
        return $"{c.Name} | {c.Type ?? "no type"} | {c.EmployerName} vs {c.TargetName} | {c.Region}: {c.Map}{(c.Turned ? " turned" : "")} ({c.Mission}), {OutfitWorld.DaysTo(c.Map, c.Layout)?.ToString() ?? "?"} days away | difficulty {c.Difficulty} | " +
               $"objectives: {objectives} | time limit {limit} | fails on: {failures} | {c.Days} days | " +
               $"pay {c.Pay} Scrip + {c.BonusPerObjective} per bonus{(c.Rest == null ? "" : $" + {c.PayPerPiece} per extra piece")} | salvage {c.SalvageSharePercent}% | {DescribeStakes(c.Stakes)} | " +
               $"enemies {enemies}, spawn x{c.Enemies.SpawnModifier:0.##}, points x{c.Enemies.PointLimitModifier:0.##} | " +
               (c.Points.Count == 0 ? "" : $"points {string.Join(", ", c.Points.Select(p => p.Name))} | ") +
               $"force {DescribeForce(c.Force)} | squadmates {c.MaxSquadmates?.ToString() ?? "any"} | twist {(c.Twist == null ? "none" : $"{c.Twist.Id} ({c.Twist.Label ?? "event"})")} | " +
               $"briefing: {c.Briefing ?? "none"}";
    }

    private static string DescribeStakes(ContractStakes s) =>
        $"stakes: standing +{s.StandingGain}/-{s.StandingLoss}, notoriety +{s.NotorietyGain}/-{s.NotorietyLoss}, target -{s.OppositionLoss}/-{s.FailedOppositionLoss}";

    private static string DescribeForce(ContractForce? force)
    {
        if (force == null)
            return "none (map's own spawning)";
        var start = string.Join(", ", force.Start.Select(s => $"{s.Count}x {s.Squad} [{string.Join(", ", s.Groups)}]"));
        var kind = force.Origin is { } o
            ? $"'{o.Kind}' ({o.Recipe}): {o.StartSquads} squad(s), {o.StartUnits} unit(s), threat {o.StartThreat}"
            : $"'{force.Id}' (hand-written)";
        return $"{kind}; start {(start == "" ? "none" : start)}; {force.Reinforcements.Count} reinforcement(s); " +
               $"hostility {force.Hostility}; {(force.Ambient ? "ambient" : force.IsFinite ? "finite" : "endless")}";
    }

    private static string Report()
    {
        var book = OutfitContracts.Book();
        var company = ActiveOutfit.Company!;
        var lines = new List<string>
        {
            $"{ActiveOutfit.Name} | {company.Date} | {company.Funds} Scrip",
            $"Accepted: {(book.Accepted == null ? "none" : Describe(book.Accepted))}",
            $"Notoriety: {book.Reputation.Notoriety}, ceiling {book.Reputation.Ceiling}",
            "Standing: " + (book.Reputation.Standings.Count == 0
                ? "none"
                : string.Join(", ", book.Reputation.Standings.Select(s => $"{s.Key} {s.Value:+0;-0;0}"))),
            $"Settled ({book.History.Count}, newest first):"
        };
        lines.AddRange(book.History.Reverse().Take(RecentContracts).Select(r =>
            $"  day {r.Date.Day} | {r.Name} for {r.EmployerId} | {r.Ending} | {r.Pay} Scrip | standing {r.StandingChange:+0;-0;0} | " +
            $"notoriety {r.NotorietyChange:+0;-0;0}{(r.Opposition is { } o ? $" | {o.FactionId} {o.Change:+0;-0;0}" : "")}"));
        return string.Join("\n", lines);
    }
}
