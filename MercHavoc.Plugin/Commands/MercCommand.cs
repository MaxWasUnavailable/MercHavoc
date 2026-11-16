using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.UI.Hub;

namespace MercHavoc.Plugin.Commands;

/// <summary>Drives the merc-mode entry flow the way the menus do.</summary>
internal sealed class MercCommand : ICommand
{
    public string Name => "merc";

    private const int RecentLedgerEntries = 10;

    public string Usage =>
        "slots | scenarios | new <name> | continue <slot> | retire <slot> | delete <slot> | company [wait <days> | next] | " +
        $"{UnitBayReport.Usage} | {SquadCommand.Usage} | {DebriefCommand.Usage} | {MarketReport.Usage} | title | picker [open|close] | hub [open [<tab>]|close] | {TabCommand.Usage} | {ContractCommand.Usage}";

    public string Description =>
        "Lists, founds (with the default starting scenario), continues, retires or deletes outfit slots, lists the starting scenarios, " +
        "shows the active outfit's company (balance, date, timeline, recent ledger), lets days pass for it or waits until its next event, " +
        "lists, selects or adds its units, lists or adds to its stock, shows the selected unit's pending refit, " +
        "lists, adds or removes the lancemates its squad fields beside the selected unit, " +
        "shows the last contract's debrief or closes it with salvage picks, repairs a unit, " +
        "lists the market's prices or buys and sells units and items there, " +
        "returns to the title screen, shows the slot picker, opens the outfit hub (on a tab) or closes it, or shows a main game menu tab (with a sub-page) or the native widget kit's sample page. 'contract' lists " +
        "the contract board, accepts a contract (loading its mission), reports standing and settled contracts, completes or " +
        "times out a running contract's mission for testing, and describes the game's missions for authoring templates.";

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
                    var founded = SessionFlow.NewOutfit(string.Join(" ", args.Skip(1)));
                    return $"Founded outfit '{founded.Metadata.Name}' (slot {founded.Id}); loading";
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
                case "refit":
                    return UnitBayReport.Refit();
                case "squad":
                    return SquadCommand.Execute(args);
                case "debrief":
                    return DebriefCommand.Debrief(args);
                case "repair":
                    return DebriefCommand.Repair(args);
                case "market":
                    return MarketReport.Run(args);
                case "title":
                    SessionFlow.ReturnToTitle();
                    return "Returning to the title screen";
                case "picker":
                    return Picker(args.Count > 1 ? args[1] : "open");
                case "hub":
                    return Hub(args);
                case "tab":
                    return TabCommand.Execute(args);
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
                $"  day {e.Date.Day} ({HubText.DaysLeft(company.Date, e.Date)}) | {HubText.Event(company, e, true)}"));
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
            var problems = StartingScenarios.Problems(s);
            var status = problems.Count == 0 ? "valid" : $"invalid: {string.Join("; ", problems)}";
            return $"{s.Id} | {s.Name} | {s.StartingFunds} Scrip | {StartingScenarios.DescribeContents(s.Units, s.Gear)} | {status}\n  {s.Blurb}";
        }).ToList();
        if (StartingScenarios.LoadProblem != null)
            lines.Insert(0, StartingScenarios.LoadProblem);
        return lines.Count == 0 ? "No starting scenarios" : string.Join("\n", lines);
    }

    private static string Hub(IReadOnlyList<string> args)
    {
        var hub = HubMenu.Instance ?? throw new CommandException("The hub isn't running");
        if (args.Count > 1 && args[1].ToLowerInvariant() == "close")
        {
            hub.Close();
            return "Hub closed";
        }

        hub.Open(args.Count > 2 ? string.Join(" ", args.Skip(2)) : null);
        return $"Hub open on tab '{hub.SelectedTab?.Title ?? "none"}'";
    }

    private static string Picker(string action)
    {
        var menu = MercModeMenu.Instance;
        if (menu == null)
            throw new CommandException("The merc-mode menu isn't running");

        if (action == "close")
        {
            menu.ClosePicker();
            return "Picker closed";
        }

        return menu.ClickEntry() ? "Clicked the title screen entry" : throw new CommandException("The title screen entry isn't there");
    }
}
