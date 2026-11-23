using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Commands;

/// <summary>Drives the outfits and the active outfit the way the menus do.</summary>
internal sealed class MercCommand : ICommand
{
    public string Name => "merc";

    private const int RecentLedgerEntries = 10;

    public string Usage =>
        "slots | scenarios | new [scenario=<id>] <name> | continue [<slot>] | retire <slot> | delete <slot> | company [wait <days> | next] | " +
        $"{UnitBayReport.Usage} | {SquadCommand.Usage} | {DeployCommand.Usage} | {DebriefCommand.Usage} | {MarketReport.Usage} | {VariantReport.Usage} | {ItemVariantReport.Usage} | {ModdedReport.Usage} | title | {TabCommand.Usage} | {ReputationCommand.Usage} | {ContractCommand.Usage}";

    public string Description =>
        "Lists, founds (with the default or the named starting scenario, as the New Game window does), continues (the most recently played without a slot), retires or deletes outfit slots, lists the starting scenarios, " +
        "shows the active outfit's company (balance, date, timeline, recent ledger), lets days pass for it or waits until its next event, " +
        "lists or adds its units, lists or adds to its stock, lists its chassis pieces or assembles a unit from them, shows the active unit's pending refit, " +
        "shows the squad deployed or last deployed and orders its squadmates, fills, empties, drags, filters, sorts, " +
        "confirms or cancels the squad selection opened by accepting a contract, " +
        "shows the last contract's debrief or closes it with salvage picks, repairs a unit, " +
        "lists the market's prices or buys and sells units and items there, " +
        "checks the variants and scenarios against vanilla content alone and lists the vanilla chassis without a variant, " +
        "lists the item variants with their problems, " +
        "lists the installed modded chassis with their derived tier, roles, threat, price and stock build, " +
        "returns to the title screen, lists or sets the outfit's notoriety and standings (setting posts a new board), or shows a main game menu tab (with a sub-page) or the native widget kit's sample page. 'contract' lists " +
        "the contract board, accepts a contract (opening its squad selection), reports reputation and settled contracts, completes or " +
        "times out a running contract's mission or fails one of its objectives for testing, gives a board contract objectives " +
        "the game mode adds, and describes the game's missions and the loaded scene's places for authoring templates.";

    public string Execute(IReadOnlyList<string> args)
    {
        var action = args.Count > 0 ? args[0].ToLowerInvariant() : "";
        try
        {
            switch (action)
            {
                case "slots":
                    var slots = SessionFlow.Slots();
                    return slots.Count == 0
                        ? "No slots"
                        : string.Join("\n", slots.Select(s =>
                            $"{s.Id} | {s.Metadata.Name} | scenario {s.Metadata.ScenarioId ?? "none"} | {s.Status} | " +
                            $"{(s.CanContinue ? "can continue" : "can't continue")} | last played {s.Metadata.LastPlayedUtc:u}"));
                case "scenarios":
                    return Scenarios();
                case "new":
                    return New(args);
                case "continue" when args.Count == 1:
                    return $"Continuing slot {SessionFlow.ContinueLatest().Id}; loading";
                case "continue":
                    var continued = SlotArgument(args);
                    SessionFlow.Continue(continued);
                    return $"Continuing slot {continued}; loading";
                case "retire":
                    var retired = SlotArgument(args);
                    SessionFlow.Retire(retired);
                    return $"Retired slot {retired}";
                case "delete":
                    var slot = SlotArgument(args);
                    SessionFlow.Delete(slot);
                    return $"Deleted slot {slot}";
                case "company":
                    return args.Count > 1 ? Wait(args) : Company();
                case "units":
                    return UnitBayReport.Units(args);
                case "stock":
                    return UnitBayReport.Stock(args);
                case "pieces":
                    return UnitBayReport.Pieces(args);
                case "refit":
                    return UnitBayReport.Refit();
                case "squad":
                    return SquadCommand.Execute(args);
                case "deploy":
                    return DeployCommand.Execute(args);
                case "debrief":
                    return DebriefCommand.Debrief(args);
                case "repair":
                    return DebriefCommand.Repair(args);
                case "market":
                    return MarketReport.Run(args);
                case "variants":
                    return VariantReport.Run();
                case "item-variants":
                    return ItemVariantReport.Run();
                case "modded":
                    return ModdedReport.Run();
                case "title":
                    SessionFlow.ReturnToTitle();
                    return "Returning to the title screen";
                case "tab":
                    return TabCommand.Execute(args);
                case "reputation":
                    return ReputationCommand.Execute(args);
                case "contract":
                    return ContractCommand.Execute(args.Skip(1).ToList());
                default:
                    throw new CommandException($"Usage: merc {Usage}");
            }
        }
        catch (InvalidOperationException e)
        {
            throw new CommandException(e.Message);
        }
    }

    // new [scenario=<id>] <name>: founds as the New Game window does.
    private static string New(IReadOnlyList<string> args)
    {
        const string scenarioPrefix = "scenario=";
        var named = args.Count > 1 && args[1].StartsWith(scenarioPrefix, StringComparison.OrdinalIgnoreCase);
        var scenarioId = named ? args[1].Substring(scenarioPrefix.Length) : null;
        var founded = TitleMenu.FoundOutfit(string.Join(" ", args.Skip(named ? 2 : 1)), scenarioId);
        return founded.Picks.Count == 0
            ? $"Founded outfit '{founded.Slot.Metadata.Name}' (slot {founded.Slot.Id}); loading"
            : $"Founded outfit '{founded.Slot.Metadata.Name}' (slot {founded.Slot.Id}); its picks drew {string.Join(", ", founded.Picks)}; " +
              "shown in the Outfit Founded window";
    }

    private static SlotId SlotArgument(IReadOnlyList<string> args) =>
        args.Count > 1 && SlotId.TryParse(args[1], out var slot) ? slot! : throw new CommandException("Expected a slot id");

    private static string Company()
    {
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");
        var lines = new List<string>
        {
            $"{ActiveOutfit.Name} | {company.Date} | {company.Funds} Scrip | " +
            (company.End == null ? "running" : Slot.Describe(company.End))
        };
        if (company.End == null && EconomyRates.Upkeep is { } upkeep)
        {
            lines.Add("Timeline:");
            lines.AddRange(company.Upcoming(upkeep).Select(e =>
                $"  day {e.Date.Day} ({MercText.DaysLeft(company.Date, e.Date)}) | {MercText.Event(company, e, true)}"));
        }

        lines.Add($"Ledger ({company.Ledger.Entries.Count} entries, newest first):");
        lines.AddRange(company.Ledger.Recent(RecentLedgerEntries).Select(entry =>
            $"  day {entry.Date.Day} | {entry.Kind} | {entry.Amount:+0;-0;0} | {entry.Description}"));
        return string.Join("\n", lines);
    }

    private static string Wait(IReadOnlyList<string> args)
    {
        var action = args[1].ToLowerInvariant();
        CalendarAdvance advance;
        if (action == "next" && args.Count == 2)
            advance = ActiveOutfit.WaitUntilNextEvent();
        else if (action == "wait" && args.Count == 3 && int.TryParse(args[2], out var days))
            advance = ActiveOutfit.Wait(days);
        else
            throw new CommandException("Usage: merc company [wait <days> | next]");

        var bankrupt = advance.WentBankrupt ? "; the outfit went bankrupt" : "";
        return $"Waited from day {advance.From.Day} to day {advance.To.Day}; {advance.Completed.Count} job(s) done, " +
               $"{advance.Charges.Count} upkeep charge(s){bankrupt}\n{Company()}";
    }

    private static string Scenarios()
    {
        var lines = StartingScenarios.All.Select(s =>
        {
            var check = StartingScenarios.Check(s);
            var status = !check.Offered ? $"hidden: {string.Join("; ", check.Unavailable)}"
                : check.Errors.Count == 0 ? "valid" : $"invalid: {string.Join("; ", check.Errors)}";
            return $"{s.Id} | {s.Name} | {s.StartingFunds} Scrip | {StartingScenarios.DescribeContents(s)} | {status}\n  {s.Blurb}";
        }).ToList();
        if (StartingScenarios.LoadProblem != null)
            lines.Insert(0, StartingScenarios.LoadProblem);
        return lines.Count == 0 ? "No starting scenarios" : string.Join("\n", lines);
    }
}
