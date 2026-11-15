using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Commands;

/// <summary>Drives the merc-mode entry flow the way the menus do.</summary>
internal sealed class MercCommand : ICommand
{
    public string Name => "merc";

    public string Usage => "slots | scenarios | new <name> | continue <slot> | delete <slot> | title | picker [open|close]";

    public string Description =>
        "Lists, founds (with the default starting scenario), continues or deletes outfit slots, lists the starting scenarios, " +
        "returns to the title screen, or shows the slot picker.";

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
                            $"{s.Id} | {s.Metadata.Name} | scenario {s.Metadata.ScenarioId ?? "none"} | last played {s.Metadata.LastPlayedUtc:u}"));
                case "scenarios":
                    return Scenarios();
                case "new":
                    var founded = SessionFlow.NewOutfit(string.Join(" ", args.Skip(1)));
                    return $"Founded outfit '{founded.Metadata.Name}' (slot {founded.Id}); loading";
                case "continue":
                    var continued = SlotArgument(args);
                    SessionFlow.Continue(continued);
                    return $"Continuing slot {continued}; loading";
                case "delete":
                    var slot = SlotArgument(args);
                    SessionFlow.Delete(slot);
                    return $"Deleted slot {slot}";
                case "title":
                    SessionFlow.ReturnToTitle();
                    return "Returning to the title screen";
                case "picker":
                    return Picker(args.Count > 1 ? args[1] : "open");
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

    private static string Scenarios()
    {
        if (StartingScenarios.All.Count == 0)
            return "No starting scenarios; see the log";

        return string.Join("\n", StartingScenarios.All.Select(s =>
        {
            var problems = StartingScenarios.Problems(s);
            var units = string.Join(", ", s.Units.Select(u => $"{u.Name} ({u.Chassis})"));
            var status = problems.Count == 0 ? "valid" : $"invalid: {string.Join("; ", problems)}";
            return $"{s.Id} | {s.Name} | {s.StartingFunds} Scrip | units {units} | {s.Gear.Sum(g => g.Count)} gear item(s) | {status}\n  {s.Blurb}";
        }));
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
